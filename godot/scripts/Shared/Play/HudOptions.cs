using System.Text;

namespace Anomaly.Client.Shared;

/// <summary>
/// The HUD's own options, in the options file as <c>hud.NAME=VALUE</c> lines (<see cref="PlayOptions"/>). Every default draws the HUD as it is
/// without them and writes no line, so a file that never set one saves as before; each is read every frame, so a change shows at once.
/// </summary>
public sealed class HudOptions
{
    public void AppendTo(StringBuilder sb)
    {
    }

    /// <summary>Sets one option by its name after <c>hud.</c>; false with the problem when the name or value is wrong.</summary>
    public bool TrySet(string name, string value, out string problem)
    {
        switch (name)
        {
            default:
                problem = "unknown HUD option";
                return false;
        }
    }
}
