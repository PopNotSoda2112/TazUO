#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>A recorded script: its steps, and how often they run</summary>
public sealed class ScriptSteps
{
    /// <summary>The steps, in order</summary>
    public List<ScriptStep> Steps { get; set; } = [];

    /// <summary>How often the steps run; 0 to go on until the script is stopped</summary>
    public int Rounds { get; set; } = 1;

    /// <summary>Makes a copy that shares nothing with this one</summary>
    /// <returns>The copy</returns>
    public ScriptSteps Copy() => FromJson(ToJson()) ?? new ScriptSteps();

    /// <summary>The steps as one line of text</summary>
    /// <returns>The text, for <see cref="FromJson"/></returns>
    public string ToJson() => JsonSerializer.Serialize(this, ScriptStepsJsonContext.Default.ScriptSteps);

    /// <summary>Reads steps back</summary>
    /// <param name="json">Text from <see cref="ToJson"/></param>
    /// <returns>The steps, or null when the text isn't readable</returns>
    public static ScriptSteps? FromJson(string json)
    {
        try
        {
            ScriptSteps? steps = JsonSerializer.Deserialize(json, ScriptStepsJsonContext.Default.ScriptSteps);

            return steps?.Steps == null || steps.Steps.Contains(null!) ? null : steps;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(ScriptSteps))]
internal sealed partial class ScriptStepsJsonContext : JsonSerializerContext;
