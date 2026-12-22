#nullable enable

using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClassicUO.Game.Managers;

namespace ClassicUO.Game.Data
{
    /// <summary>The shape of <see cref="SpellsCustom.FILE_NAME"/></summary>
    /// <remarks>
    /// <code>
    /// { "schools": [ { "name": "Holy Man", "spells": [
    ///     { "id": 782, "name": "Smite", "powerWords": "Percutiat", "gumpIcon": 2416,
    ///       "manaCost": 20, "minSkill": 40, "tithingCost": 80, "targetType": "Harmful" } ] } ] }
    /// </code>
    /// <c>id</c> is the number the client sends to cast (on RunUO-style servers one more than the server's spell
    /// number). <c>smallGumpIcon</c> defaults to <c>gumpIcon</c>; <c>targetType</c> to Neutral.
    /// </remarks>
    public sealed class SpellSchoolsFile
    {
        public List<SpellSchoolJson?>? Schools { get; set; }
    }

    /// <summary>One school in <see cref="SpellSchoolsFile"/></summary>
    public sealed class SpellSchoolJson
    {
        public string? Name { get; set; }

        public List<CustomSpellJson?>? Spells { get; set; }
    }

    /// <summary>One spell in <see cref="SpellSchoolJson"/></summary>
    public sealed class CustomSpellJson
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? PowerWords { get; set; }
        public int GumpIcon { get; set; }
        public int SmallGumpIcon { get; set; }
        public int ManaCost { get; set; }
        public int MinSkill { get; set; }
        public int TithingCost { get; set; }
        public TargetType TargetType { get; set; } = TargetType.Neutral;
    }

    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        UseStringEnumConverter = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    )]
    [JsonSerializable(typeof(SpellSchoolsFile))]
    public partial class SpellSchoolsJsonContext : JsonSerializerContext
    {
    }
}
