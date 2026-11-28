using Errify.SharedKernel.Results;
using Errify.UserProfile.Application;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Commands.UpdateDonationSettings;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Application.Queries.GetDonationSettings;
using Errify.UserProfile.Domain.Entities;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.UserProfile;

[Trait("Category", "Unit")]
public sealed class DonationSettingsTests
{
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    [Fact]
    public async Task GetDonationSettings_WhenNoRowExists_ReturnsDefaultDisabledDto()
    {
        IDonationSettingsRepository repo = Substitute.For<IDonationSettingsRepository>();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns((DonationSettings?)null);

        var handler = new GetDonationSettingsQueryHandler(repo);
        Result<DonationSettingsDto> result = await handler.HandleAsync(new GetDonationSettingsQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.IsEnabled.Should().BeFalse();
        result.Value.BankName.Should().BeEmpty();
        result.Value.AccountNumber.Should().BeEmpty();
        result.Value.UpdatedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task UpdateDonationSettings_WhenEnabledWithoutBankOrAccount_ReturnsFailure()
    {
        IDonationSettingsRepository repo = Substitute.For<IDonationSettingsRepository>();
        IUserProfileUnitOfWork uow = Substitute.For<IUserProfileUnitOfWork>();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));

        var handler = new UpdateDonationSettingsCommandHandler(repo, uow, clock);

        Result<DonationSettingsDto> missingBank = await handler.HandleAsync(new UpdateDonationSettingsCommand(
            IsEnabled: true,
            BankName: "   ",
            AccountNumber: "0123456789",
            AccountHolder: "NGUYEN VAN A",
            QrImageUrl: null,
            Message: null,
            UpdatedByUserId: Guid.NewGuid()));

        missingBank.IsFailure.Should().BeTrue();
        missingBank.Error.Should().Be(UserProfileErrors.InvalidDonationBankName);

        Result<DonationSettingsDto> missingAccount = await handler.HandleAsync(new UpdateDonationSettingsCommand(
            IsEnabled: true,
            BankName: "Vietcombank",
            AccountNumber: "",
            AccountHolder: "NGUYEN VAN A",
            QrImageUrl: null,
            Message: null,
            UpdatedByUserId: Guid.NewGuid()));

        missingAccount.IsFailure.Should().BeTrue();
        missingAccount.Error.Should().Be(UserProfileErrors.InvalidDonationAccountNumber);
    }

    [Fact]
    public async Task UpdateDonationSettings_WhenQrImageUsesUnsafeScheme_ReturnsFailure()
    {
        IDonationSettingsRepository repo = Substitute.For<IDonationSettingsRepository>();
        IUserProfileUnitOfWork uow = Substitute.For<IUserProfileUnitOfWork>();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));

        var handler = new UpdateDonationSettingsCommandHandler(repo, uow, clock);

        Result<DonationSettingsDto> result = await handler.HandleAsync(new UpdateDonationSettingsCommand(
            IsEnabled: true,
            BankName: "MB Bank",
            AccountNumber: "99998888",
            AccountHolder: "ERRIFY",
            QrImageUrl: "javascript:alert(1)",
            Message: "Cam on ban",
            UpdatedByUserId: Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(UserProfileErrors.InvalidDonationQrImage);
    }

    [Fact]
    public async Task UpdateDonationSettings_WhenValidDataUriOrHttpsUrl_SavesAndReturnsDto()
    {
        DateTimeOffset now = new(2026, 11, 28, 12, 30, 0, TimeSpan.Zero);
        IDonationSettingsRepository repo = Substitute.For<IDonationSettingsRepository>();
        IUserProfileUnitOfWork uow = Substitute.For<IUserProfileUnitOfWork>();
        var clock = new FixedTimeProvider(now);
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns((DonationSettings?)null);

        var handler = new UpdateDonationSettingsCommandHandler(repo, uow, clock);
        const string samplePngDataUri = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+X2dIAAAAASUVORK5CYII=";

        Result<DonationSettingsDto> result = await handler.HandleAsync(new UpdateDonationSettingsCommand(
            IsEnabled: true,
            BankName: "  Vietcombank  ",
            AccountNumber: " 0123456789 ",
            AccountHolder: " NGUYEN VAN A ",
            QrImageUrl: samplePngDataUri,
            Message: " Ung ho Errify ",
            UpdatedByUserId: Guid.NewGuid()));

        result.IsSuccess.Should().BeTrue();
        result.Value.IsEnabled.Should().BeTrue();
        result.Value.BankName.Should().Be("Vietcombank");
        result.Value.AccountNumber.Should().Be("0123456789");
        result.Value.AccountHolder.Should().Be("NGUYEN VAN A");
        result.Value.QrImageUrl.Should().Be(samplePngDataUri);
        result.Value.Message.Should().Be("Ung ho Errify");
        result.Value.UpdatedAtUtc.Should().Be(now);

        await repo.Received(1).AddAsync(Arg.Any<DonationSettings>(), Arg.Any<CancellationToken>());
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
