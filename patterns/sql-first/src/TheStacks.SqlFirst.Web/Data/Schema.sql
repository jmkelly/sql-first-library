PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Members (
    MemberId INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName TEXT NOT NULL,
    Email TEXT NOT NULL UNIQUE,
    IsActive INTEGER NOT NULL DEFAULT 1,
    JoinedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE IF NOT EXISTS Books (
    BookId INTEGER PRIMARY KEY AUTOINCREMENT,
    Title TEXT NOT NULL,
    Author TEXT NOT NULL,
    Isbn TEXT NOT NULL UNIQUE,
    IsAvailable INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS LibrarySettings (
    SettingId INTEGER PRIMARY KEY CHECK (SettingId = 1),
    LoanPeriodDays INTEGER NOT NULL CHECK (LoanPeriodDays > 0),
    MaxActiveLoans INTEGER NOT NULL CHECK (MaxActiveLoans > 0),
    DailyFineRate REAL NOT NULL CHECK (DailyFineRate >= 0)
);

CREATE TABLE IF NOT EXISTS Loans (
    LoanId INTEGER PRIMARY KEY AUTOINCREMENT,
    MemberId INTEGER NOT NULL REFERENCES Members(MemberId),
    BookId INTEGER NOT NULL REFERENCES Books(BookId),
    BorrowedAt TEXT NOT NULL,
    DueAt TEXT NOT NULL,
    ReturnedAt TEXT NULL,
    FineAmount REAL NOT NULL DEFAULT 0,
    FinePaid INTEGER NOT NULL DEFAULT 0,
    CHECK (DueAt > BorrowedAt),
    CHECK (FineAmount >= 0)
);

CREATE UNIQUE INDEX IF NOT EXISTS UX_Loans_ActiveBook ON Loans(BookId) WHERE ReturnedAt IS NULL;
CREATE INDEX IF NOT EXISTS IX_Loans_ActiveMember ON Loans(MemberId) WHERE ReturnedAt IS NULL;

DROP TRIGGER IF EXISTS trg_Loans_BorrowRules;
CREATE TRIGGER trg_Loans_BorrowRules
BEFORE INSERT ON Loans
BEGIN
    SELECT RAISE(ABORT, 'Member not found.')
    WHERE NOT EXISTS (SELECT 1 FROM Members WHERE MemberId = NEW.MemberId);

    SELECT RAISE(ABORT, 'Member is inactive.')
    WHERE EXISTS (SELECT 1 FROM Members WHERE MemberId = NEW.MemberId AND IsActive = 0);

    SELECT RAISE(ABORT, 'Book not found.')
    WHERE NOT EXISTS (SELECT 1 FROM Books WHERE BookId = NEW.BookId);

    SELECT RAISE(ABORT, 'Book is already on loan.')
    WHERE EXISTS (SELECT 1 FROM Books WHERE BookId = NEW.BookId AND IsAvailable = 0);

    SELECT RAISE(ABORT, 'Member has reached the active loan limit.')
    WHERE (SELECT COUNT(*) FROM Loans WHERE MemberId = NEW.MemberId AND ReturnedAt IS NULL)
          >= (SELECT MaxActiveLoans FROM LibrarySettings WHERE SettingId = 1);

    SELECT RAISE(ABORT, 'Member has unpaid fines.')
    WHERE EXISTS (
        SELECT 1 FROM Loans
        WHERE MemberId = NEW.MemberId
          AND ReturnedAt IS NOT NULL
          AND FinePaid = 0
          AND FineAmount > 0
    );
END;

DROP TRIGGER IF EXISTS trg_Loans_BorrowBook;
CREATE TRIGGER trg_Loans_BorrowBook
AFTER INSERT ON Loans
BEGIN
    UPDATE Books SET IsAvailable = 0 WHERE BookId = NEW.BookId;
END;

DROP TRIGGER IF EXISTS trg_Loans_ReturnRules;
CREATE TRIGGER trg_Loans_ReturnRules
BEFORE UPDATE OF ReturnedAt ON Loans
WHEN NEW.ReturnedAt IS NOT NULL AND OLD.ReturnedAt IS NOT NULL
BEGIN
    SELECT RAISE(ABORT, 'Loan has already been returned.');
END;

DROP TRIGGER IF EXISTS trg_Loans_ReturnFine;
CREATE TRIGGER trg_Loans_ReturnFine
AFTER UPDATE OF ReturnedAt ON Loans
WHEN NEW.ReturnedAt IS NOT NULL AND OLD.ReturnedAt IS NULL
BEGIN
    UPDATE Loans
    SET FineAmount = CASE
        WHEN julianday(date(NEW.ReturnedAt)) > julianday(date(NEW.DueAt))
        THEN CAST(julianday(date(NEW.ReturnedAt)) - julianday(date(NEW.DueAt)) AS INTEGER)
             * (SELECT DailyFineRate FROM LibrarySettings WHERE SettingId = 1)
        ELSE 0
    END
    WHERE LoanId = NEW.LoanId;

    UPDATE Loans
    SET FinePaid = CASE WHEN FineAmount = 0 THEN 1 ELSE 0 END
    WHERE LoanId = NEW.LoanId;

    UPDATE Books SET IsAvailable = 1 WHERE BookId = NEW.BookId;
END;

DROP VIEW IF EXISTS vw_BooksJson;
CREATE VIEW vw_BooksJson AS
SELECT COALESCE(json_group_array(json(Json)), '[]') AS Json
FROM (
    SELECT json_object(
        'BookId', BookId,
        'Title', Title,
        'Author', Author,
        'Isbn', Isbn,
        'IsAvailable', json(CASE WHEN IsAvailable = 1 THEN 'true' ELSE 'false' END)
    ) AS Json
    FROM Books
    ORDER BY Title
);

DROP VIEW IF EXISTS vw_MembersJson;
CREATE VIEW vw_MembersJson AS
SELECT COALESCE(json_group_array(json(Json)), '[]') AS Json
FROM (
    SELECT json_object(
        'MemberId', m.MemberId,
        'FullName', m.FullName,
        'Email', m.Email,
        'IsActive', json(CASE WHEN m.IsActive = 1 THEN 'true' ELSE 'false' END),
        'JoinedAt', m.JoinedAt,
        'ActiveLoans', (SELECT COUNT(*) FROM Loans l WHERE l.MemberId = m.MemberId AND l.ReturnedAt IS NULL),
        'OutstandingFines', COALESCE((SELECT SUM(l.FineAmount) FROM Loans l WHERE l.MemberId = m.MemberId AND l.ReturnedAt IS NOT NULL AND l.FinePaid = 0), 0)
    ) AS Json
    FROM Members m
    ORDER BY m.FullName
);

DROP VIEW IF EXISTS vw_Loans;
CREATE VIEW vw_Loans AS
SELECT
    l.LoanId,
    l.MemberId,
    l.BorrowedAt,
    json_object(
        'LoanId', l.LoanId,
        'MemberId', l.MemberId,
        'MemberName', m.FullName,
        'BookId', l.BookId,
        'BookTitle', b.Title,
        'BorrowedAt', l.BorrowedAt,
        'DueAt', l.DueAt,
        'ReturnedAt', l.ReturnedAt,
        'FineAmount', l.FineAmount,
        'FinePaid', json(CASE WHEN l.FinePaid = 1 THEN 'true' ELSE 'false' END),
        'DaysOverdue', CASE
            WHEN l.ReturnedAt IS NULL AND julianday(date('now')) > julianday(date(l.DueAt))
            THEN CAST(julianday(date('now')) - julianday(date(l.DueAt)) AS INTEGER)
            ELSE 0
        END
    ) AS Json
FROM Loans l
INNER JOIN Members m ON m.MemberId = l.MemberId
INNER JOIN Books b ON b.BookId = l.BookId;

DROP VIEW IF EXISTS vw_LoansJson;
CREATE VIEW vw_LoansJson AS
SELECT COALESCE(json_group_array(json(Json)), '[]') AS Json
FROM (SELECT Json FROM vw_Loans ORDER BY BorrowedAt DESC);

INSERT INTO LibrarySettings (SettingId, LoanPeriodDays, MaxActiveLoans, DailyFineRate)
SELECT 1, 14, 3, 0.50
WHERE NOT EXISTS (SELECT 1 FROM LibrarySettings WHERE SettingId = 1);

INSERT INTO Books (Title, Author, Isbn)
SELECT Title, Author, Isbn FROM (
    SELECT 'The Pragmatic Programmer' AS Title, 'Andrew Hunt & David Thomas' AS Author, '978-0201616224' AS Isbn
    UNION ALL SELECT 'Designing Data-Intensive Applications', 'Martin Kleppmann', '978-1449373320'
    UNION ALL SELECT 'Clean Code', 'Robert C. Martin', '978-0132350884'
    UNION ALL SELECT 'The Mythical Man-Month', 'Frederick P. Brooks Jr.', '978-0201835953'
    UNION ALL SELECT 'Refactoring', 'Martin Fowler', '978-0134757599'
    UNION ALL SELECT 'Working Effectively with Legacy Code', 'Michael C. Feathers', '978-0131177055'
    UNION ALL SELECT 'Domain-Driven Design', 'Eric Evans', '978-0321125217'
    UNION ALL SELECT 'SQL Server Query Tuning and Optimization', 'Benjamin Nevarez', '978-1803242620'
)
WHERE NOT EXISTS (SELECT 1 FROM Books);

INSERT INTO Members (FullName, Email, IsActive)
SELECT FullName, Email, IsActive FROM (
    SELECT 'Ada Lovelace' AS FullName, 'ada@example.com' AS Email, 1 AS IsActive
    UNION ALL SELECT 'Grace Hopper', 'grace@example.com', 1
    UNION ALL SELECT 'Alan Turing', 'alan@example.com', 0
)
WHERE NOT EXISTS (SELECT 1 FROM Members);
