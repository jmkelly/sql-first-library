"""Locust workload for The Stacks pattern backends.

The runner (``loadtest/run.sh``) uses two focused scenarios so every pattern
gets the same data:

* ``read`` - readers only. Four routes the shared UI uses, against the seed
  catalogue.
* ``write`` - writers only. Each writer owns one member/book pair and loops
  borrow -> return.

A mixed read/write scenario is possible with ``STACKS_READERS`` and
``STACKS_WRITERS`` both set, but it is not the default: every borrow appends a
returned loan row, so the unfiltered ``GET /api/loans`` payload grows during the
run and faster patterns would read more data than slower ones.

Success JSON is PascalCase by contract; the writer parses ``LoanId`` exactly as
the UI does.
"""

from __future__ import annotations

import os
from queue import Empty, Queue

from locust import HttpUser, constant, task

REQUEST_TIMEOUT = float(os.environ.get("STACKS_REQUEST_TIMEOUT", "10"))
READ_WAIT_MS = float(os.environ.get("STACKS_READ_WAIT_MS", "0"))
WRITER_WAIT_MS = float(os.environ.get("STACKS_WRITER_WAIT_MS", "50"))

# The runner always sets both variables so the user split is exact. When they
# are unset (a hand-run Locust UI session), default to the readers and let
# Locust's --users control the count.
READERS_SETTING = os.environ.get("STACKS_READERS")
WRITERS_SETTING = os.environ.get("STACKS_WRITERS")
READERS = int(READERS_SETTING) if READERS_SETTING is not None else 0
WRITERS = int(WRITERS_SETTING) if WRITERS_SETTING is not None else 0
DEFAULT_READ_ONLY = READERS_SETTING is None and WRITERS_SETTING is None

# Member 1 and member 2 are active, member 3 is inactive. Each pair uses a
# different book and no member holds more than three active loans at once
# because a writer holds only one loan at a time.
WRITER_PAIRS = (
    (1, 1),
    (1, 2),
    (1, 3),
    (2, 4),
    (2, 5),
    (2, 6),
)

PAIR_POOL: Queue[tuple[int, int]] = Queue()
for _pair in WRITER_PAIRS:
    PAIR_POOL.put(_pair)


class Reader(HttpUser):
    """The shared UI's read mix: catalogue, register, ledger and filtered ledger."""

    fixed_count = READERS
    weight = 1 if READERS > 0 or DEFAULT_READ_ONLY else 0
    wait_time = constant(READ_WAIT_MS / 1000.0)

    @task(5)
    def books(self) -> None:
        self.client.get("/api/books", name="/api/books", timeout=REQUEST_TIMEOUT)

    @task(3)
    def members(self) -> None:
        self.client.get("/api/members", name="/api/members", timeout=REQUEST_TIMEOUT)

    @task(3)
    def loans(self) -> None:
        self.client.get("/api/loans", name="/api/loans", timeout=REQUEST_TIMEOUT)

    @task(2)
    def member_loans(self) -> None:
        self.client.get(
            "/api/loans?memberId=1",
            name="/api/loans?memberId={memberId}",
            timeout=REQUEST_TIMEOUT,
        )


class Writer(HttpUser):
    """Borrow and return one book in a loop.

    ``fixed_count`` makes the runner's ``--writers`` number exact. With zero
    writers the class has weight 0 and Locust removes it entirely.
    """

    fixed_count = WRITERS
    weight = 1 if WRITERS > 0 else 0
    wait_time = constant(WRITER_WAIT_MS / 1000.0)

    def on_start(self) -> None:
        self.pair: tuple[int, int] | None = None
        try:
            self.pair = PAIR_POOL.get_nowait()
        except Empty:
            # More writer users than pairs. The runner caps writers at six,
            # but stay useful rather than failing the whole run.
            pass

    def on_stop(self) -> None:
        if self.pair is not None:
            PAIR_POOL.put(self.pair)
            self.pair = None

    def _borrow(self, member_id: int, book_id: int) -> int | None:
        for attempt in (1, 2):
            with self.client.post(
                "/api/loans",
                json={"memberId": member_id, "bookId": book_id},
                name="/api/loans [borrow]",
                timeout=REQUEST_TIMEOUT,
                catch_response=True,
            ) as response:
                if response.status_code == 201:
                    try:
                        return int(response.json()["LoanId"])
                    except (KeyError, TypeError, ValueError) as ex:
                        response.failure(f"borrow response has no LoanId: {ex!r}")
                        return None

                body = response.text[:200]
                response.failure(f"borrow {response.status_code}: {body}")

                # A return that failed on a previous iteration can leave this
                # pair's book on loan. Recover it once, then retry the borrow.
                if attempt == 1 and "already on loan" in body:
                    self._recover(member_id, book_id)
                    continue

                return None

        return None

    def _recover(self, member_id: int, book_id: int) -> None:
        with self.client.get(
            f"/api/loans?memberId={member_id}",
            name="/api/loans?memberId={memberId}",
            timeout=REQUEST_TIMEOUT,
            catch_response=True,
        ) as response:
            if response.status_code != 200:
                response.failure(f"recovery read {response.status_code}: {response.text[:200]}")
                return

            try:
                loans = response.json()
            except ValueError as ex:
                response.failure(f"recovery read is not JSON: {ex!r}")
                return

        active = [
            loan
            for loan in loans
            if loan.get("BookId") == book_id and loan.get("ReturnedAt") is None
        ]
        if not active:
            return

        loan_id = active[0]["LoanId"]
        with self.client.post(
            f"/api/loans/{loan_id}/return",
            name="/api/loans/{loanId}/return",
            timeout=REQUEST_TIMEOUT,
            catch_response=True,
        ) as response:
            if response.status_code != 200:
                response.failure(f"recovery return {response.status_code}: {response.text[:200]}")

    def _return(self, loan_id: int) -> None:
        with self.client.post(
            f"/api/loans/{loan_id}/return",
            name="/api/loans/{loanId}/return",
            timeout=REQUEST_TIMEOUT,
            catch_response=True,
        ) as response:
            if response.status_code != 200:
                response.failure(f"return {response.status_code}: {response.text[:200]}")

    @task
    def borrow_and_return(self) -> None:
        if self.pair is None:
            self.client.get("/api/loans", name="/api/loans", timeout=REQUEST_TIMEOUT)
            return

        member_id, book_id = self.pair
        loan_id = self._borrow(member_id, book_id)
        if loan_id is not None:
            self._return(loan_id)
