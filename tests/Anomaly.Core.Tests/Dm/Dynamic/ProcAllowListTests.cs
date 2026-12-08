using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;

namespace Anomaly.Core.Tests.Dynamic;

/// <summary>
/// A call by name binds a method of the Tg assembly only under a name tg defines (DmProcNames) or with [DmCallable]: a public helper of
/// the translated code that no DM code declares (a macro expansion such as rustg_file_write) cannot be reached through a stored proc name.
/// </summary>
public class ProcAllowListTests
{
    [Fact]
    public void AGlobalProcBindsByNameOnlyWhenTgDefinesIt()
    {
        Assert.NotNull(Dm.proc_owner(null, "HrefToken"));
        Assert.NotNull(Dm.proc_owner(null, "/proc/qdel"));
        Assert.Null(Dm.proc_owner(null, "rustg_file_write"));
        Assert.Null(Dm.proc_owner(null, "/proc/rustg_file_write"));
        Assert.Null(Dm.proc_owner("x", "rustg_file_write"));
    }

    [Fact]
    public void AnInstanceProcBindsByNameOnlyWhenTgDefinesItOnTheTypeOrAParent()
    {
        Assert.True(DmBinder.ResolvesOn(typeof(datum), "RegisterSignal")); // tg's, defined on /datum
        Assert.True(DmBinder.ResolvesOn(typeof(obj_item_crowbar), "RegisterSignal")); // and inherited
        Assert.True(DmBinder.ResolvesOn(typeof(datum), "New")); // the language's own, overridden by tg
        Assert.False(DmBinder.ResolvesOn(typeof(datum), "GetType"));
        Assert.False(DmBinder.ResolvesOn(typeof(obj_item_crowbar), "SEND_SIGNAL")); // a macro's expansion
        Assert.False(DmBinder.ResolvesOn(typeof(datum), "dm_assign_id"));
        // a port method that is called by name carries the attribute
        Assert.True(DmBinder.ResolvesOn(typeof(obj_machinery_field_generator), "active__varset"));
        // a tg proc of another type is no proc of this one
        Assert.False(DmBinder.ResolvesOn(typeof(datum), "on_attack_hand"));
    }
}
