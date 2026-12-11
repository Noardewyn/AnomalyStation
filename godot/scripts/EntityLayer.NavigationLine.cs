using System.Linq;
using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client;

// DEVIATION(DV1345): the Navigate verb's path line (private images of navigation.dmi lying on their tiles) shines as tg animates it
// (NavigationShine); the server sends only the values its animation ends on.
public partial class EntityLayer
{
    private const string LineShader = @"shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
uniform sampler2D picture : source_color, filter_nearest;
uniform float alpha = 1.0;
uniform float lift = 0.0;
void fragment() {
	vec4 c = texture(picture, UV);
	ALBEDO = mix(c.rgb, vec3(1.0), lift);
	ALPHA = c.a * alpha;
}
";

    private static Shader s_lineShader;

    // An image of the line by its entity id (minus its image id): when it was first drawn and when last.
    private readonly Dictionary<long, (double Since, double Drawn)> _lineSeen = new();
    // The first image id of the images first drawn at one time (one path laid at once): an image's place along its path.
    private readonly Dictionary<double, long> _lineBatchFirst = new();
    private double _linePruned;

    private bool IsNavigationLine(Anomaly.Protocol.AppearanceEntry root)
        => NavigationShine.IsLine(_tables.ResolveResource(root.Icon) ?? _tables.ResolveString(root.Icon));

    private static ShaderMaterial NavigationLineMaterial(Texture2D picture)
    {
        s_lineShader ??= new Shader { Code = LineShader };
        var material = new ShaderMaterial { Shader = s_lineShader };
        material.SetShaderParameter("picture", picture);
        return material;
    }

    // Sets the line image's shine now (its material is NavigationLineMaterial's).
    private void ShineNavigationLine(long entityId, ShaderMaterial material, double now)
    {
        long imageId = -entityId;
        if (!_lineSeen.TryGetValue(entityId, out var seen))
            seen = (now, now);
        _lineSeen[entityId] = (seen.Since, now);
        _lineBatchFirst[seen.Since] = _lineBatchFirst.TryGetValue(seen.Since, out long first) ? Math.Min(first, imageId) : imageId;
        int index = (int)Math.Clamp(imageId - _lineBatchFirst[seen.Since], 0, int.MaxValue);
        (float alpha, float red) = NavigationShine.At(now - seen.Since, index);
        material.SetShaderParameter("alpha", alpha / 255f);
        // the lift toward white is linear light: the red of #bbffff in sRGB
        material.SetShaderParameter("lift", Mathf.Pow(red / 255f, 2.2f));
        PruneNavigationLine(now);
    }

    private void PruneNavigationLine(double now)
    {
        if (now - _linePruned < 2.0)
            return;
        _linePruned = now;
        foreach (long id in _lineSeen.Where(p => now - p.Value.Drawn > 2.0).Select(p => p.Key).ToList())
            _lineSeen.Remove(id);
        foreach (double at in _lineBatchFirst.Keys.Where(at => !_lineSeen.Values.Any(v => v.Since == at)).ToList())
            _lineBatchFirst.Remove(at);
    }
}
