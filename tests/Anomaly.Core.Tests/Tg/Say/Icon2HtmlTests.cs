using Anomaly.Core.Tg;
using Anomaly.Core.Tests.Tg.Pilot.Lists;

namespace Anomaly.Core.Tests.Tg.Say;

/// <summary>
/// icon2html (__HELPERS/icons.dm:957), a chat line's picture: an img of tg's classes whose source is the icon's recipe, which the client
/// draws from its own icons (DV937), its state kept by the direction it always names.
/// </summary>
public class Icon2HtmlTests
{
    [Fact]
    public void An_icon_file_and_state_become_an_img_of_its_recipe()
    {
        using var w = new SmokeListsWorld();
        string html = GlobalProcs.icon2html("icons/obj/storage/toolbox.dmi", "viewer", "red");
        Assert.StartsWith("<img class=' icon icon-red' src='iconops:icons/obj/storage/toolbox.dmi|red|1|", html, StringComparison.Ordinal);
        Assert.EndsWith("'>", html, StringComparison.Ordinal);
        Assert.Equal(html.Split("src='")[1].TrimEnd('>', '\''), GlobalProcs.icon2html("icons/obj/storage/toolbox.dmi", "viewer", "red", sourceonly: true));
        Assert.Contains("class='bigicon icon icon-red'", GlobalProcs.icon2html("icons/obj/storage/toolbox.dmi", "viewer", "red", extra_classes: "bigicon"), StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_to_draw_or_nobody_to_show_is_no_picture()
    {
        using var w = new SmokeListsWorld();
        Assert.Null(GlobalProcs.icon2html(null, "viewer"));
        Assert.Null(GlobalProcs.icon2html("icons/obj/storage/toolbox.dmi", null, "red"));
    }
}
