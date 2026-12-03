using Microsoft.Extensions.DependencyInjection;
using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Application.Exceptions;
using TheStacks.Layered.Application.Models;
using TheStacks.Layered.Application.Services;
using TheStacks.Layered.Infrastructure.Repositories;

namespace TheStacks.Layered.Tests;

[Collection("database")]
public sealed class ApplicationServiceTests
{
    private readonly SqliteFixture _fixture;

    public ApplicationServiceTests(SqliteFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ApplicationService_BorrowAndReturn_AppliesRules()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);

        var borrowed = await _fixture.WithServiceAsync(service =>
            service.BorrowAsync(new BorrowLoanRequest(memberId, bookId)));

        Assert.True(borrowed.LoanId > 0);
        Assert.Equal(memberId, borrowed.MemberId);
        Assert.Equal(bookId, borrowed.BookId);
        Assert.InRange(
            borrowed.DueAt,
            DateTime.UtcNow.AddDays(13.9),
            DateTime.UtcNow.AddDays(14.1));

        var returned = await _fixture.WithServiceAsync(service =>
            service.ReturnAsync(borrowed.LoanId));

        Assert.Equal(borrowed.LoanId, returned.LoanId);
        Assert.Equal(0, returned.DaysLate);
        Assert.Equal(0m, returned.FineAmount);
    }

    [Fact]
    public async Task ApplicationService_InactiveMember_ThrowsBusinessRule()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture, isActive: false);
        var bookId = await TestData.CreateBookAsync(_fixture);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await _fixture.WithServiceAsync(service =>
                service.BorrowAsync(new BorrowLoanRequest(memberId, bookId))));

        Assert.Equal("Member is inactive.", error.Message);
    }

    [Fact]
    public async Task ApplicationService_SecondBorrowOfBook_ThrowsBusinessRule()
    {
        var firstMemberId = await TestData.CreateMemberAsync(_fixture);
        var secondMemberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);

        await _fixture.WithServiceAsync(service =>
            service.BorrowAsync(new BorrowLoanRequest(firstMemberId, bookId)));

        var error = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await _fixture.WithServiceAsync(service =>
                service.BorrowAsync(new BorrowLoanRequest(secondMemberId, bookId))));

        Assert.Equal("Book is already on loan.", error.Message);
    }

    [Fact]
    public void Composition_ResolvesApplicationServiceAndEfRepositories()
    {
        using var scope = _fixture.Services.CreateScope();

        Assert.IsType<LibraryService>(
            scope.ServiceProvider.GetRequiredService<ILibraryService>());
        Assert.IsType<EfBookRepository>(
            scope.ServiceProvider.GetRequiredService<IBookRepository>());
        Assert.IsType<EfMemberRepository>(
            scope.ServiceProvider.GetRequiredService<IMemberRepository>());
        Assert.IsType<EfLoanRepository>(
            scope.ServiceProvider.GetRequiredService<ILoanRepository>());
        Assert.IsType<EfLibrarySettingsRepository>(
            scope.ServiceProvider.GetRequiredService<ILibrarySettingsRepository>());
        Assert.IsType<EfUnitOfWork>(
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
    }
}
