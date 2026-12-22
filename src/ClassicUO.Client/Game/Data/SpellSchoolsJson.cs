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
    ///     { "id": 782, "name": "Smite", "powerWords": "Percutiat", "icons": [ { "gump": 2416, "hue": 1071 } ],
    ///       "manaCost": 20, "minSkill": 40, "tithingCost": 80, "targetType": "Harmful" } ] } ] }
    /// </code>
    /// <c>id</c> is the number the client sends to cast (on RunUO-style servers one more than the server's spell
    /// number). <c>icons</c> lists every picture the server's spellbooks draw the spell with, the first being the
    /// default (see <see cref="SpellsCustom.GetIcon"/>); <c>hue</c> is the server's gump hue, 0 for none.
    /// <c>targetType</c> defaults to Neutral.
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
        public List<SpellIconJson?>? Icons { get; set; }
        public int ManaCost { get; set; }
        public int MinSkill { get; set; }
        public int TithingCost { get; set; }
        public TargetType TargetType { get; set; } = TargetType.Neutral;
    }

    /// <summary>One picture in <see cref="CustomSpellJson.Icons"/></summary>
    public sealed class SpellIconJson
    {
        public int Gump { get; set; }
        public int Hue { get; set; }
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
