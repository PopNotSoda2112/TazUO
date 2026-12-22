#nullable enable
using Xunit;

namespace ClassicUO.UnitTests.Fixtures;

/// <summary>
/// Serializes the tests that load <see cref="ClassicUO.Game.Data.SpellsCustom" />, which is process-wide static
/// state xUnit would otherwise let two test classes fight over. No fixture: the collection exists only for the
/// ordering.
/// </summary>
[CollectionDefinition(Name)]
public class SpellsCustomCollection
{
    public const string Name = "SpellsCustom collection";
}
