using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Revkora.Blockchain
{
    public enum AssetStatus { Active, Locked }

    /// <summary>Draft of the record in docs/CANOPY.md. Not a claim about the current Canopy API.</summary>
    public sealed class ChainAsset
    {
        public string AssetId;
        public string OwnerId;
        public string DefinitionId;
        public int DefinitionVersion;
        public AssetStatus Status;
    }

    /// <summary>Read-only ownership boundary. No keys, signing, tokens or transfers in this phase.</summary>
    public interface IAssetOwnershipProvider
    {
        bool IsAvailable { get; }
        Task<bool> OwnsAsync(string ownerId, string assetId, CancellationToken cancel = default);
        Task<IReadOnlyList<ChainAsset>> GetInventoryAsync(string ownerId, CancellationToken cancel = default);
    }

    /// <summary>Default: no chain. The game must remain fully playable with this provider.</summary>
    public sealed class DisabledOwnershipProvider : IAssetOwnershipProvider
    {
        public bool IsAvailable => false;
        public Task<bool> OwnsAsync(string ownerId, string assetId, CancellationToken cancel = default) => Task.FromResult(false);
        public Task<IReadOnlyList<ChainAsset>> GetInventoryAsync(string ownerId, CancellationToken cancel = default) =>
            Task.FromResult<IReadOnlyList<ChainAsset>>(new ChainAsset[0]);
    }

    /// <summary>In-memory fixture for tests and UI work. It never touches a network.</summary>
    public sealed class MockOwnershipProvider : IAssetOwnershipProvider
    {
        private readonly List<ChainAsset> _assets;
        public MockOwnershipProvider(IEnumerable<ChainAsset> assets) => _assets = new List<ChainAsset>(assets);
        public bool IsAvailable { get; set; } = true;

        public Task<bool> OwnsAsync(string ownerId, string assetId, CancellationToken cancel = default)
        {
            cancel.ThrowIfCancellationRequested();
            return Task.FromResult(IsAvailable && _assets.Exists(a => a.AssetId == assetId && a.OwnerId == ownerId));
        }

        public Task<IReadOnlyList<ChainAsset>> GetInventoryAsync(string ownerId, CancellationToken cancel = default)
        {
            cancel.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<ChainAsset>>(
                IsAvailable ? _assets.FindAll(a => a.OwnerId == ownerId) : new List<ChainAsset>());
        }
    }
}
