using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client;

public partial class MapRenderer
{
    // DEVIATION(DV1434): tg's plumbing connection stubs are drawn as floor markers while a plumbing tool is held (Render/PlumbingMarkers),
    // not in the machine's picture, where a standing picture would show a side's stub above or below the machine
    private bool IsPlumbingStub(TableRef overlay)
        => _replica != null && _replica.TryGetAppearance(overlay, out AppearanceEntry o) && _replica.ResolveResource(o.Icon) == PlumbingMarks.ConnectsIcon;
}
