using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class CareerStore
{
    private const int MaximumTransferAmount = 100_000;

    public async Task<EconomySnapshot> GetEconomySnapshotAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var created = !_careers.ContainsKey(accountId);
            var career = GetOrCreateLocked(accountId);
            if (created)
            {
                try
                {
                    await SaveLockedAsync(cancellationToken);
                }
                catch
                {
                    _careers.Remove(accountId);
                    throw;
                }
            }

            return BuildEconomySnapshot(career);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<EconomyActionResult> PurchaseVehicleAsync(
        Guid accountId,
        string vehicleId,
        CancellationToken cancellationToken = default)
    {
        if (!EconomyCatalog.TryGetVehicle(vehicleId, out var offer))
        {
            var current = await GetCareerAndEconomyAsync(accountId, cancellationToken);
            return EconomyFailure("unknown_vehicle", "That vehicle is not in the dealership.", current.Career, current.Economy);
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var owned = career.OwnedVehicleIds ?? Array.Empty<string>();

            if (owned.Contains(offer.VehicleId, StringComparer.OrdinalIgnoreCase))
            {
                return EconomyFailure("vehicle_already_owned", "You already own this vehicle.", BuildSnapshot(career), BuildEconomySnapshot(career));
            }

            if (career.WalletBalance < offer.Price)
            {
                return EconomyFailure("insufficient_funds", "You do not have enough IR Credits.", BuildSnapshot(career), BuildEconomySnapshot(career));
            }

            var updated = career with
            {
                WalletBalance = career.WalletBalance - offer.Price,
                OwnedVehicleIds = owned.Append(offer.VehicleId).ToArray(),
                ActiveVehicleId = career.ActiveVehicleId ?? offer.VehicleId
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return EconomySuccess(BuildSnapshot(updated), BuildEconomySnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<EconomyActionResult> SelectVehicleAsync(
        Guid accountId,
        string vehicleId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var owned = career.OwnedVehicleIds ?? Array.Empty<string>();

            if (!EconomyCatalog.TryGetVehicle(vehicleId, out var offer) ||
                !owned.Contains(offer.VehicleId, StringComparer.OrdinalIgnoreCase))
            {
                return EconomyFailure("vehicle_not_owned", "You can only select a vehicle you own.", BuildSnapshot(career), BuildEconomySnapshot(career));
            }

            var updated = career with { ActiveVehicleId = offer.VehicleId };
            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return EconomySuccess(BuildSnapshot(updated), BuildEconomySnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<EconomyActionResult> PurchasePropertyAsync(
        Guid accountId,
        string propertyId,
        CancellationToken cancellationToken = default)
    {
        if (!EconomyCatalog.TryGetProperty(propertyId, out var offer))
        {
            var current = await GetCareerAndEconomyAsync(accountId, cancellationToken);
            return EconomyFailure("unknown_property", "That property is not listed for sale.", current.Career, current.Economy);
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var owned = career.OwnedPropertyIds ?? Array.Empty<string>();

            if (owned.Contains(offer.PropertyId, StringComparer.OrdinalIgnoreCase))
            {
                return EconomyFailure("property_already_owned", "You already own this property.", BuildSnapshot(career), BuildEconomySnapshot(career));
            }

            if (career.WalletBalance < offer.Price)
            {
                return EconomyFailure("insufficient_funds", "You do not have enough IR Credits.", BuildSnapshot(career), BuildEconomySnapshot(career));
            }

            var updated = career with
            {
                WalletBalance = career.WalletBalance - offer.Price,
                OwnedPropertyIds = owned.Append(offer.PropertyId).ToArray(),
                ActivePropertyId = career.ActivePropertyId ?? offer.PropertyId
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return EconomySuccess(BuildSnapshot(updated), BuildEconomySnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<EconomyActionResult> SelectPropertyAsync(
        Guid accountId,
        string propertyId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var owned = career.OwnedPropertyIds ?? Array.Empty<string>();

            if (!EconomyCatalog.TryGetProperty(propertyId, out var offer) ||
                !owned.Contains(offer.PropertyId, StringComparer.OrdinalIgnoreCase))
            {
                return EconomyFailure("property_not_owned", "You can only set a home you own.", BuildSnapshot(career), BuildEconomySnapshot(career));
            }

            var updated = career with { ActivePropertyId = offer.PropertyId };
            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return EconomySuccess(BuildSnapshot(updated), BuildEconomySnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<TransferActionResult> TransferCreditsAsync(
        Guid senderId,
        Guid recipientId,
        int amount,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var senderExisted = _careers.TryGetValue(senderId, out var oldSender);
            var recipientExisted = _careers.TryGetValue(recipientId, out var oldRecipient);
            var sender = oldSender ?? CreateStarterCareer(senderId);
            var recipient = oldRecipient ?? CreateStarterCareer(recipientId);

            if (senderId == Guid.Empty || recipientId == Guid.Empty || senderId == recipientId)
            {
                return TransferFailure("invalid_transfer", "Choose another player to receive the transfer.", sender, recipient, amount);
            }

            if (amount < 1 || amount > MaximumTransferAmount)
            {
                return TransferFailure("transfer_amount_invalid", "Transfers must be between 1 and 100,000 IR Credits.", sender, recipient, amount);
            }

            if (sender.WalletBalance < amount)
            {
                return TransferFailure("insufficient_funds", "You do not have enough IR Credits for this transfer.", sender, recipient, amount);
            }

            if ((long)recipient.WalletBalance + amount > MaximumBalance)
            {
                return TransferFailure("recipient_wallet_full", "The recipient wallet cannot hold that many credits.", sender, recipient, amount);
            }

            var updatedSender = sender with { WalletBalance = sender.WalletBalance - amount };
            var updatedRecipient = recipient with { WalletBalance = recipient.WalletBalance + amount };
            _careers[senderId] = updatedSender;
            _careers[recipientId] = updatedRecipient;

            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                RestoreCareer(senderId, senderExisted, oldSender);
                RestoreCareer(recipientId, recipientExisted, oldRecipient);
                throw;
            }

            return new TransferActionResult(
                true,
                null,
                null,
                BuildSnapshot(updatedSender),
                BuildEconomySnapshot(updatedSender),
                BuildSnapshot(updatedRecipient),
                BuildEconomySnapshot(updatedRecipient),
                amount);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<IReadOnlyDictionary<Guid, CareerSnapshot>> AwardGroupRewardsAsync(
        IReadOnlyDictionary<Guid, int> rewards,
        CancellationToken cancellationToken = default)
    {
        if (rewards is null || rewards.Count == 0 ||
            rewards.Any(pair => pair.Key == Guid.Empty || pair.Value < 0))
        {
            throw new ArgumentException("Valid group reward entries are required.", nameof(rewards));
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var previous = new Dictionary<Guid, StoredCareer?>();
            var updated = new Dictionary<Guid, StoredCareer>();

            foreach (var pair in rewards)
            {
                var existed = _careers.TryGetValue(pair.Key, out var oldCareer);
                previous[pair.Key] = existed ? oldCareer : null;
                var career = oldCareer ?? CreateStarterCareer(pair.Key);
                var newBalance = (int)Math.Min(MaximumBalance, (long)career.WalletBalance + pair.Value);
                updated[pair.Key] = career with { WalletBalance = newBalance };
            }

            foreach (var pair in updated)
            {
                _careers[pair.Key] = pair.Value;
            }

            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                foreach (var pair in previous)
                {
                    RestoreCareer(pair.Key, pair.Value is not null, pair.Value);
                }

                throw;
            }

            return updated.ToDictionary(pair => pair.Key, pair => BuildSnapshot(pair.Value));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    private async Task<(CareerSnapshot Career, EconomySnapshot Economy)> GetCareerAndEconomyAsync(
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var career = await GetSnapshotAsync(accountId, cancellationToken);
        var economy = await GetEconomySnapshotAsync(accountId, cancellationToken);
        return (career, economy);
    }

    private static EconomySnapshot BuildEconomySnapshot(StoredCareer career)
    {
        return new EconomySnapshot(
            career.WalletBalance,
            (career.OwnedVehicleIds ?? Array.Empty<string>()).ToArray(),
            career.ActiveVehicleId,
            (career.OwnedPropertyIds ?? Array.Empty<string>()).ToArray(),
            career.ActivePropertyId);
    }

    private static EconomyActionResult EconomySuccess(
        CareerSnapshot career,
        EconomySnapshot economy) =>
        new(true, null, null, career, economy);

    private static EconomyActionResult EconomyFailure(
        string code,
        string message,
        CareerSnapshot career,
        EconomySnapshot economy) =>
        new(false, code, message, career, economy);

    private static TransferActionResult TransferFailure(
        string code,
        string message,
        StoredCareer sender,
        StoredCareer recipient,
        int amount) =>
        new(
            false,
            code,
            message,
            BuildSnapshot(sender),
            BuildEconomySnapshot(sender),
            BuildSnapshot(recipient),
            BuildEconomySnapshot(recipient),
            amount);

    private void RestoreCareer(Guid accountId, bool existed, StoredCareer? previous)
    {
        if (existed && previous is not null)
        {
            _careers[accountId] = previous;
        }
        else
        {
            _careers.Remove(accountId);
        }
    }
}

public sealed partial class CareerStore
{
    private sealed partial record StoredCareer
    {
        public string[] OwnedVehicleIds { get; init; } = Array.Empty<string>();
        public string? ActiveVehicleId { get; init; }
        public string[] OwnedPropertyIds { get; init; } = Array.Empty<string>();
        public string? ActivePropertyId { get; init; }
    }
}
