using System.Diagnostics;
using Anomaly.Core.Luau;
using static Anomaly.Core.Luau.LuauNative;

namespace Anomaly.Core.Tests.Luau;

/// <summary>
/// The C# binding of Luau (src/Core/Luau): scripts run, an error is a status, the time and memory limits stop a runaway script, a host
/// function that fails answers a status instead of raising an error through its own frame, and userdata are told when the collector frees them.
/// </summary>
public class LuauBindingTests
{
    private static LuaVm Create(long limit = 0)
    {
        LuaVm vm = LuaVm.Create(limit);
        Assert.NotNull(vm);
        return vm;
    }

    // Runs the chunk on a new thread: the status, and the thread (its stack holds the results or the error).
    private static (int Status, IntPtr Thread) Run(LuaVm vm, string code, double limitMilliseconds = 0)
    {
        vm.NewThread(out IntPtr thread);
        Assert.True(LuaVm.Load(thread, "=test", LuaVm.Compile(code)), Lua.ToText(thread, -1));
        vm.BeginRun(limitMilliseconds);
        int status = vm.Resume(thread, IntPtr.Zero, 0);
        vm.EndRun();
        return (status, thread);
    }

    [Fact]
    public void AChunkRunsAndReturnsItsValues()
    {
        using LuaVm vm = Create();
        (int status, IntPtr thread) = Run(vm, "return 1 + 2, 'x'");
        Assert.Equal(OK, status);
        Assert.Equal(2, Lua.Top(thread));
        Assert.Equal(3, Lua.ToNumber(thread, 1));
        Assert.Equal("x", Lua.ToText(thread, 2));
    }

    [Fact]
    public void AnErrorIsAStatusWithItsMessage()
    {
        using LuaVm vm = Create();
        (int status, IntPtr thread) = Run(vm, "error('boom')");
        Assert.Equal(ERRRUN, status);
        Assert.Contains("boom", Lua.ToText(thread, -1));
    }

    [Fact]
    public void ASyntaxErrorIsReportedByLoad()
    {
        using LuaVm vm = Create();
        vm.NewThread(out IntPtr thread);
        Assert.False(LuaVm.Load(thread, "=test", LuaVm.Compile("local = =")));
        Assert.NotNull(Lua.ToText(thread, -1));
    }

    [Fact]
    public void YieldAndResumeCarryValuesAcrossTheCall()
    {
        using LuaVm vm = Create();
        (int status, IntPtr thread) = Run(vm, "local x = coroutine.yield(7); return x * 2");
        Assert.Equal(YIELD, status);
        Assert.Equal(7, Lua.ToNumber(thread, 1));
        lua_settop(thread, 0);
        lua_pushnumber(thread, 21);
        Assert.Equal(OK, vm.Resume(thread, IntPtr.Zero, 1));
        Assert.Equal(42, Lua.ToNumber(thread, 1));
    }

    [Fact]
    public void AnInfiniteLoopIsBrokenByTheTimeLimit()
    {
        using LuaVm vm = Create();
        var clock = Stopwatch.StartNew();
        (int status, _) = Run(vm, "while true do end", limitMilliseconds: 150);
        Assert.Equal(BREAK, status);
        Assert.True(vm.TimedOut);
        Assert.InRange(clock.ElapsedMilliseconds, 100, 5000);
        // the state still works
        (int next, IntPtr thread) = Run(vm, "return 5");
        Assert.Equal(OK, next);
        Assert.Equal(5, Lua.ToNumber(thread, 1));
    }

    [Fact]
    public void ALoopInsideAPcallIsBrokenToo()
    {
        using LuaVm vm = Create();
        (int status, _) = Run(vm, "pcall(function() while true do end end)", limitMilliseconds: 150);
        Assert.True(status == BREAK || status == ERRRUN, "status " + status);
        Assert.True(vm.TimedOut);
    }

    [Fact]
    public void ALoopInsideAMetamethodIsStoppedByTheTimeLimit()
    {
        using LuaVm vm = Create();
        var clock = Stopwatch.StartNew();
        (int status, _) = Run(vm, "local t = setmetatable({}, {__index = function() while true do end end}); return t.x", limitMilliseconds: 150);
        Assert.Equal(ERRRUN, status);
        Assert.True(vm.TimedOut);
        Assert.InRange(clock.ElapsedMilliseconds, 100, 5000);
        (int next, _) = Run(vm, "return 1");
        Assert.Equal(OK, next);
    }

    [Fact]
    public void ALoopInsideASortComparatorIsStoppedByTheTimeLimit()
    {
        using LuaVm vm = Create();
        (int status, _) = Run(vm, "local t = {3, 2, 1}; table.sort(t, function(a, b) while true do end end)", limitMilliseconds: 150);
        Assert.Equal(ERRRUN, status);
        Assert.True(vm.TimedOut);
        (int next, _) = Run(vm, "return 1");
        Assert.Equal(OK, next);
    }

    [Fact]
    public void AnAllocationPastTheMemoryLimitFailsTheScriptNotTheProcess()
    {
        using LuaVm vm = Create(limit: 8 * 1024 * 1024);
        (int status, _) = Run(vm, "local s = string.rep('x', 64 * 1024 * 1024); return #s");
        Assert.True(status == ERRMEM || status == ERRRUN, "status " + status);
        // a smaller allocation still works afterwards
        (int next, IntPtr thread) = Run(vm, "return #string.rep('x', 1024)");
        Assert.Equal(OK, next);
        Assert.Equal(1024, Lua.ToNumber(thread, 1));
    }

    [Fact]
    public void AHostFunctionThatThrowsAnswersAStatusTheScriptCanRaise()
    {
        using LuaVm vm = Create();
        vm.Host = L => throw new InvalidOperationException("host failed");
        vm.PushHostFunction(vm.Main);
        Lua.SetField(vm.Main, GLOBALSINDEX, "host");
        (int status, IntPtr thread) = Run(vm, "local ok, message = host(); return ok, message");
        Assert.Equal(OK, status);
        Assert.False(Lua.ToBoolean(thread, 1));
        Assert.Equal("host failed", Lua.ToText(thread, 2));
    }

    [Fact]
    public void AHostFunctionCanTakeAndReturnValues()
    {
        using LuaVm vm = Create();
        vm.Host = L =>
        {
            double a = Lua.ToNumber(L, 1), b = Lua.ToNumber(L, 2);
            lua_pushboolean(L, 1);
            lua_pushnumber(L, a + b);
            return 2;
        };
        vm.PushHostFunction(vm.Main);
        Lua.SetField(vm.Main, GLOBALSINDEX, "host");
        (int status, IntPtr thread) = Run(vm, "local ok, sum = host(3, 4); return sum");
        Assert.Equal(OK, status);
        Assert.Equal(7, Lua.ToNumber(thread, 1));
    }

    [Fact]
    public void UserdataTellTheHostWhenTheyAreCollected()
    {
        using LuaVm vm = Create();
        var freed = new List<long>();
        vm.ObjectFreed = freed.Add;
        // a metatable for the tag, then a userdata the script drops
        lua_createtable(vm.Main, 0, 0);
        lua_setuserdatametatable(vm.Main, LuaVm.ObjectTag);
        Lua.PushObject(vm.Main, 77);
        Lua.Pop(vm.Main);
        vm.Collect();
        Assert.Contains(77L, freed);
    }

    [Fact]
    public void ClosingTwiceIsHarmless()
    {
        LuaVm vm = Create();
        vm.Dispose();
        vm.Dispose();
        Assert.True(vm.Closed);
    }

    [Fact]
    public void TheStandardLibraryHasNoWayOutOfTheState()
    {
        using LuaVm vm = Create();
        (int status, IntPtr thread) = Run(vm, "return type(io), type(os.execute), type(os.getenv), type(os.remove), type(os.exit), type(require), type(dofile), type(loadfile), type(package)");
        Assert.Equal(OK, status);
        for (int i = 1; i <= 9; i++)
            Assert.Equal("nil", Lua.ToText(thread, i));
    }

    [Fact]
    public void ARunawayLoopThatAllocatesIsStoppedWhereverItRuns()
    {
        // the stop is raised at the next safepoint of the VM, the collector's included: loops that build garbage in a metamethod,
        // a sort comparator and a gsub callback must end with an error, never a crash
        string[] loops =
        {
            "local t = setmetatable({}, {__index = function() local x = {} while true do x = {x, tostring(x)} end end}); return t.a",
            "table.sort({3, 2, 1}, function(a, b) local s = '' while true do s = s .. 'x' if #s > 1000 then s = '' end end end)",
            "return string.gsub('abc', '%w', function(c) local t = {} while true do t[#t % 100 + 1] = {c} end end)",
            "return ('x'):rep(10):gsub('x', function() while true do end end)",
        };
        foreach (string loop in loops)
        {
            using LuaVm vm = Create(limit: 128 * 1024 * 1024);
            (int status, _) = Run(vm, loop, limitMilliseconds: 150);
            Assert.True(status == ERRRUN || status == BREAK || status == ERRMEM, loop + " -> " + status);
            (int next, IntPtr thread) = Run(vm, "return 1 + 1");
            Assert.Equal(OK, next);
            Assert.Equal(2, Lua.ToNumber(thread, 1));
        }
    }

    [Fact]
    public void NestedResumesCountTowardTheVmsOwnCallDepth()
    {
        using LuaVm vm = Create();
        // a host function that resumes a new thread running the same script, passing the running thread as the one that resumes it
        int depth = 0;
        vm.Host = L =>
        {
            depth++;
            vm.NewThread(out IntPtr inner);
            LuaVm.Load(inner, "=inner", LuaVm.Compile("host()"));
            int status = vm.Resume(inner, L, 0);
            lua_pushboolean(L, 1);
            lua_pushnumber(L, status);
            return 2;
        };
        vm.PushHostFunction(vm.Main);
        Lua.SetField(vm.Main, GLOBALSINDEX, "host");
        (int outer, _) = Run(vm, "host()");
        Assert.Equal(OK, outer);
        Assert.InRange(depth, 2, 400); // the VM's limit on nested C calls ends the recursion with an error status of the inner threads
    }

    [Fact]
    public void ANestedRunThatTimesOutLeavesNoRaisingInterruptForTheHostToPushUnder()
    {
        using LuaVm vm = Create(limit: 128 * 1024 * 1024);
        // the outer script's host function runs an inner script that never ends inside a metamethod (so only a raised error can stop it),
        // then pushes values back (every allocation of it calls the interrupt from the collector)
        int innerStatus = -1;
        vm.Host = L =>
        {
            vm.NewThread(out IntPtr inner);
            LuaVm.Load(inner, "=inner", LuaVm.Compile("setmetatable({}, {__index = function() while true do local t = {} end end}).a"));
            vm.BeginRun(0);
            innerStatus = vm.Resume(inner, L, 0);
            vm.EndRun();
            lua_pushboolean(L, 1);
            for (int i = 0; i < 4000; i++)
            {
                Lua.PushString(L, new string('x', 2000 + i));
                lua_createtable(L, 8, 8);
                Lua.Pop(L, 2);
            }
            lua_pushnumber(L, 1);
            return 2;
        };
        vm.PushHostFunction(vm.Main);
        Lua.SetField(vm.Main, GLOBALSINDEX, "host");
        (int status, _) = Run(vm, "host() return 1", limitMilliseconds: 150);
        Assert.Equal(ERRRUN, innerStatus);
        Assert.True(status == OK || status == BREAK || status == ERRRUN, "status " + status);
        // the state is usable, and the managed interrupt is back
        (int next, IntPtr thread) = Run(vm, "return 2 + 2");
        Assert.Equal(OK, next);
        Assert.Equal(4, Lua.ToNumber(thread, 1));
        (int again, _) = Run(vm, "while true do end", limitMilliseconds: 100);
        Assert.Equal(BREAK, again);
    }

    [Fact]
    public void TheHostIsToldWhatItMayStillPush()
    {
        using LuaVm vm = Create(limit: 1024 * 1024);
        Assert.True(vm.CanHold(1024));
        Assert.False(vm.CanHold(2L * 1024 * 1024));
        Assert.False(LuaVm.TableFits(1L << 26));
        using LuaVm unlimited = Create();
        Assert.False(unlimited.CanHold(1L << 31)); // a string past Luau's own size limit, whatever the memory limit
    }

    [Fact]
    public void ToTextReadsOnlyStringsAndLeavesNumbersAlone()
    {
        using LuaVm vm = Create();
        lua_pushnumber(vm.Main, 5);
        Assert.Null(Lua.ToText(vm.Main, -1));
        Assert.Equal(LuauNative.TNUMBER, Lua.Type(vm.Main, -1)); // not converted in place
        Lua.PushString(vm.Main, "hi");
        Assert.Equal("hi", Lua.ToText(vm.Main, -1));
    }
}
