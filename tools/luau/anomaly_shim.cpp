// The port's own C helpers, built into the Luau library next to Luau's API (CMakeLists.txt, build-linux.sh).
#include "lua.h"
#include "lualib.h"

#include <stdlib.h>

// Frees what luau_compile returned: luacode.h asks for the library's own free(), whose CRT a managed caller cannot name.
ANOMALY_API void anomaly_free(void* p)
{
    free(p);
}

// The interrupt installed once a script ran past its time limit where the managed interrupt could not yield. Luau
// also calls the interrupt from the garbage collector (gc >= 0), where raising would corrupt it: only the VM's own
// calls (gc < 0) raise, as Luau's REPL does on Ctrl-C (CLI/src/Repl.cpp).
ANOMALY_API void anomaly_timeout_interrupt(lua_State* L, int gc)
{
    if (gc >= 0)
        return;
    lua_rawcheckstack(L, 1); // room for the error string
    luaL_error(L, "Lua execution limit exceeded");
}
