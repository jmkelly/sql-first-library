using Microsoft.Extensions.Logging;
using TheStacks.Ddd.Domain.Common;
using TheStacks.Ddd.Domain.Events;

namespace TheStacks.Ddd.Infrastructure.DomainEvents;

/// <summary>The demo's event consumer: it records what the aggregates decided.</summary>
public sealed class LoggingDomainEventHandler(ILogger<LoggingDomainEventHandler> logger) : IDomainEventHandler
{
    public Task HandleAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        switch (domainEvent)
        {
            case BookBorrowed borrowed:
                logger.LogInformation(
                    "Book {BookId} borrowed by member {MemberId} until {DueAt:o}.",
                    borrowed.BookId.Value,
                    borrowed.MemberId.Value,
                    borrowed.DueAt.Value);
                break;

            case BookReturned returned:
                logger.LogInformation(
                    "Loan {LoanId} returned {DaysLate} day(s) late with a fine of {Fine:0.00}.",
                    returned.LoanId.Value,
                    returned.DaysLate,
                    returned.Fine.Amount);
                break;

            case FinesPaid paid:
                logger.LogInformation(
                    "Member {MemberId} paid {Amount:0.00} in fines.",
                    paid.MemberId.Value,
                    paid.AmountPaid.Amount);
                break;
        }

        return Task.CompletedTask;
    }
}
