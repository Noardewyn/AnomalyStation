# Builds Luau's VM and compiler into one shared library with a C API, for the admin Lua editor's binding.
# The Luau source is not in the repository: build.sh fetches the pinned release and passes its path as LUAU_SOURCE.
cmake_minimum_required(VERSION 3.24)
project(anomaly_luau C CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
if(NOT LUAU_SOURCE)
    message(FATAL_ERROR "set LUAU_SOURCE to the unpacked Luau release")
endif()

if(MSVC)
    set(EXPORT "__declspec(dllexport)")
    add_compile_options(/MT$<$<CONFIG:Debug>:d>)
    set_source_files_properties(${LUAU_SOURCE}/VM/src/lvmexecute.cpp PROPERTIES COMPILE_FLAGS /d2ssa-pre-)
else()
    set(EXPORT "__attribute__((visibility(\"default\")))")
    add_compile_options(-fno-math-errno -fvisibility=hidden)
endif()

# Sources.cmake adds sources to every Luau target by name: declare them all, build only the VM and the compiler's chain.
foreach(t Luau.Common Luau.Ast Luau.Bytecode Luau.Compiler Luau.VM Luau.Inliner Luau.Config Luau.CodeGen Luau.Analysis Luau.Require isocline Luau.CLI.lib)
    add_library(${t} OBJECT EXCLUDE_FROM_ALL)
endforeach()
# its paths are relative to Luau's root: rewrite them absolute before including it here
file(READ ${LUAU_SOURCE}/Sources.cmake sources)
string(REGEX REPLACE "\n([ \t]+)([A-Za-z_][A-Za-z0-9_./-]*\\.(h|cpp|c))" "\n\\1${LUAU_SOURCE}/\\2" sources "${sources}")
file(WRITE ${CMAKE_BINARY_DIR}/LuauSources.cmake "${sources}")
include(${CMAKE_BINARY_DIR}/LuauSources.cmake)

set(parts Luau.Common Luau.Ast Luau.Bytecode Luau.Compiler Luau.VM)
foreach(t ${parts})
    target_include_directories(${t} PRIVATE
        ${LUAU_SOURCE}/Common/include ${LUAU_SOURCE}/Ast/include ${LUAU_SOURCE}/Bytecode/include
        ${LUAU_SOURCE}/Compiler/include ${LUAU_SOURCE}/VM/include ${LUAU_SOURCE}/VM/src)
    # longjmp errors: luaL_error must not throw C++ exceptions through extern "C" frames
    target_compile_definitions(${t} PRIVATE LUA_USE_LONGJMP=1 "LUA_API=extern \"C\" ${EXPORT}" "LUACODE_API=extern \"C\" ${EXPORT}")
endforeach()

add_library(luau SHARED ${CMAKE_CURRENT_SOURCE_DIR}/anomaly_shim.cpp)
target_include_directories(luau PRIVATE ${LUAU_SOURCE}/VM/include)
target_compile_definitions(luau PRIVATE LUA_USE_LONGJMP=1 "LUA_API=extern \"C\"" "ANOMALY_API=extern \"C\" ${EXPORT}")
foreach(t ${parts})
    target_sources(luau PRIVATE $<TARGET_OBJECTS:${t}>)
endforeach()
if(NOT MSVC)
    target_link_libraries(luau PRIVATE m)
endif()
