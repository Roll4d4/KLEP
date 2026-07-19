using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Roll4d4.Klep.Core;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Compiles each authored Key asset once for one Unity runtime owner.
    /// Sources that reference the same asset therefore share the exact immutable
    /// Core definition object. Different assets may not claim the same stable ID.
    /// </summary>
    public sealed class KLEPKeyDefinitionCache
    {
        private readonly Dictionary<KLEPKeyAsset, KLEPKeyDefinition> definitionsByAsset =
            new Dictionary<KLEPKeyAsset, KLEPKeyDefinition>(AssetReferenceComparer.Instance);
        private readonly Dictionary<string, KLEPKeyAsset> assetsByStableId =
            new Dictionary<string, KLEPKeyAsset>(StringComparer.Ordinal);

        public int Count => definitionsByAsset.Count;

        public IReadOnlyList<KLEPKeyDefinition> GetDefinitionsSnapshot()
        {
            var definitions = new List<KLEPKeyDefinition>(
                definitionsByAsset.Values);
            definitions.Sort((left, right) => StringComparer.Ordinal.Compare(
                left.Id.Value,
                right.Id.Value));
            return new ReadOnlyCollection<KLEPKeyDefinition>(definitions);
        }

        public KLEPKeyDefinition GetOrCompile(KLEPKeyAsset asset)
        {
            if (asset == null)
            {
                throw new ArgumentNullException(nameof(asset));
            }

            if (definitionsByAsset.TryGetValue(asset, out KLEPKeyDefinition cached))
            {
                return cached;
            }

            KLEPKeyDefinition compiled = asset.CompileDefinition();
            string stableId = compiled.Id.Value;
            if (assetsByStableId.TryGetValue(
                    stableId, out KLEPKeyAsset existingAsset) &&
                !ReferenceEquals(existingAsset, asset))
            {
                throw new InvalidOperationException(
                    $"KLEP Key assets '{existingAsset.name}' and '{asset.name}' " +
                    $"both claim stable ID '{stableId}'. One stable Key ID must " +
                    "identify one authored asset within a Neuron runner.");
            }

            definitionsByAsset.Add(asset, compiled);
            assetsByStableId.Add(stableId, asset);
            return compiled;
        }

        private sealed class AssetReferenceComparer : IEqualityComparer<KLEPKeyAsset>
        {
            internal static AssetReferenceComparer Instance { get; } =
                new AssetReferenceComparer();

            public bool Equals(KLEPKeyAsset left, KLEPKeyAsset right) =>
                ReferenceEquals(left, right);

            public int GetHashCode(KLEPKeyAsset asset) =>
                asset == null ? 0 : RuntimeHelpers.GetHashCode(asset);
        }
    }
}
