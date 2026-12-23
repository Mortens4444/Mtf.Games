using Mtf.Games.Interfaces;

namespace Mtf.Games.General;

/// <summary>A choice of a setting: its words on the Settings page and the value kept.</summary>
public sealed record MenuChoice(string Label, string Value);

/// <summary>
/// A setting of the Settings page of <see cref="MenuGameEngine"/>: its name, the key it is kept under in the host's
/// settings (<see cref="IGameSettings"/>), its choices and the one it has by default. The game reads it when it starts.
/// </summary>
public sealed record MenuSetting(string Name, string Key, IReadOnlyList<MenuChoice> Choices, int Default = 0)
{
    /// <summary>The index of the choice kept in the settings, or the default.</summary>
    public int IndexIn(IGameSettings? settings)
    {
        if (settings?.ReadSetting(Key) is { } value)
        {
            for (var k = 0; k < Choices.Count; k++)
            {
                if (Choices[k].Value == value)
                {
                    return k;
                }
            }
        }

        return Math.Clamp(Default, 0, Choices.Count - 1);
    }

    /// <summary>The value of the choice kept in the settings, or of the default.</summary>
    public string ValueIn(IGameSettings? settings) => Choices[IndexIn(settings)].Value;

    /// <summary>The value kept in the settings of a context (when it keeps settings), or the default.</summary>
    public string ValueIn(object? context) => ValueIn(context as IGameSettings);
}
