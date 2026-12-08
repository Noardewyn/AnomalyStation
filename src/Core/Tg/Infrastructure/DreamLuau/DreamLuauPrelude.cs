namespace Anomaly.Core.Tg;

/// <summary>
/// The Luau side of dreamluau's globals (the object metamethods, <c>dm</c>, <c>list</c>, <c>pointer</c>, <c>_exec</c>, <c>sleep</c>,
/// <c>loadstring</c>, <c>print</c>, <c>require</c>). Every function that reaches the host calls <c>host(op, ...)</c>, which answers
/// <c>true, results...</c> or <c>false, message</c>; it is here, in Luau, that a failure becomes <c>error()</c>, because the host
/// function must never raise a Lua error itself (LuauNative). The ops are <see cref="DreamLuauState"/>'s <c>OP_*</c> constants.
/// </summary>
internal static class DreamLuauPrelude
{
    public const string Source = """
        local host, state_id = ...

        local function ret(ok, ...)
            if ok then return ... end
            error((...), 2)
        end

        local meta = {}
        local function iter_next(l, i) return ret(host(20, l, i)) end

        meta.__index = function(o, k)
            local ok, kind, v = host(1, o, k)
            if not ok then error(kind, 2) end
            if kind == 2 then
                return function(_, ...) return ret(host(6, o, v, ...)) end
            end
            return v
        end
        meta.__newindex = function(o, k, v)
            local ok, e = host(2, o, k, v)
            if not ok then error(e, 2) end
        end
        meta.__len = function(o) return ret(host(3, o)) end
        meta.__tostring = function(o) return ret(host(4, o)) end
        meta.__eq = function(a, b) return ret(host(5, a, b)) end
        meta.__iter = function(o) return iter_next, o, 0 end

        local dm = {}
        dm.global_procs = setmetatable({}, {
            __index = function(_, name)
                return function(...) return ret(host(7, name, ...)) end
            end,
        })
        dm.get_var = function(o, name) return ret(host(9, o, name)) end
        dm.new = function(path, ...) return ret(host(8, path, ...)) end
        dm.is_valid_ref = function(v) return ret(host(10, v)) end
        setmetatable(dm, {
            __index = function(_, k)
                if k == "usr" then return ret(host(11)) end
                return nil
            end,
        })

        local list = {}
        for _, name in { "add", "copy", "cut", "find", "insert", "join", "remove", "remove_all", "splice", "swap", "to_table", "from_table", "filter" } do
            list[name] = function(...) return ret(host(12, name, ...)) end
        end

        local pointer = {}
        pointer.read = function(p) return ret(host(21, "read", p)) end
        pointer.write = function(p, v) return ret(host(21, "write", p, v)) end
        pointer.unwrap = function(p) return ret(host(21, "unwrap", p)) end

        local exec = setmetatable({}, {
            __index = function(_, k) return ret(host(18, k)) end,
        })

        _G.dm = dm
        _G.list = list
        _G.pointer = pointer
        _G._exec = exec
        _G._state_id = state_id
        _G.sleep = function()
            ret(host(15))
            coroutine.yield()
        end
        _G.loadstring = function(code, name) return ret(host(14, code, name or "loadstring")) end
        _G.print = function(...)
            local parts = {}
            for i = 1, select("#", ...) do
                parts[i] = tostring((select(i, ...)))
            end
            ret(host(13, table.unpack(parts, 1, select("#", ...))))
        end
        local loaded = {}
        _G.require = function(name)
            local m = loaded[name]
            if m ~= nil then return m end
            local f = ret(host(16, name))
            local r = f(name)
            if r == nil then r = true end
            loaded[name] = r
            return r
        end
        _G.getfenv = nil
        _G.setfenv = nil

        for _, lib in { string, table, math, bit32, os, coroutine, utf8, buffer, debug, vector } do
            table.freeze(lib)
        end
        table.freeze(getmetatable(""))
        table.freeze(meta)

        return meta, dm
        """;
}
