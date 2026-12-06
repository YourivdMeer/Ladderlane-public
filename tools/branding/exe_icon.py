"""The icon of the window while the app is loading (Windows only, standard library only).

When Godot creates its window it takes the window icon from the icon group GODOT_ICON in the exe.
The Windows export of Godot 4.7.2 writes the project icon into the exe under another name, so that
lookup fails: the taskbar shows the default Windows icon until the engine sets the project icon,
after the main scene has loaded. Explorer is not affected; it takes the first icon group.

    py -I tools/branding/exe_icon.py --fix export/Ladderlane/Ladderlane.exe
        adds the one icon group of the exe again under the name GODOT_ICON (same language, same
        icons); does nothing when the exe has GODOT_ICON already; fails when there is not exactly
        one icon group
    py -I tools/branding/exe_icon.py --check export/Ladderlane/Ladderlane.exe
        exit 0 when the exe has an icon group GODOT_ICON, 1 when not

Run by tools/export.sh after the export.
"""
import argparse
import ctypes
import sys
from ctypes import wintypes

RT_GROUP_ICON = 14
GROUP_NAME = "GODOT_ICON"
LOAD_AS_DATA = 0x2 | 0x20  # LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE

_k32 = ctypes.WinDLL("kernel32", use_last_error=True)
_k32.LoadLibraryExW.restype = wintypes.HMODULE
_k32.LoadLibraryExW.argtypes = [wintypes.LPCWSTR, wintypes.HANDLE, wintypes.DWORD]
_k32.FreeLibrary.argtypes = [wintypes.HMODULE]
_k32.FindResourceW.restype = wintypes.HRSRC
_k32.FindResourceW.argtypes = [wintypes.HMODULE, wintypes.LPCWSTR, ctypes.c_void_p]
_k32.FindResourceExW.restype = wintypes.HRSRC
_k32.FindResourceExW.argtypes = [wintypes.HMODULE, ctypes.c_void_p, ctypes.c_void_p, wintypes.WORD]
_k32.LoadResource.restype = wintypes.HGLOBAL
_k32.LoadResource.argtypes = [wintypes.HMODULE, wintypes.HRSRC]
_k32.LockResource.restype = ctypes.c_void_p
_k32.LockResource.argtypes = [wintypes.HGLOBAL]
_k32.SizeofResource.restype = wintypes.DWORD
_k32.SizeofResource.argtypes = [wintypes.HMODULE, wintypes.HRSRC]
_ENUM_NAME = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HMODULE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p)
_ENUM_LANG = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HMODULE, ctypes.c_void_p, ctypes.c_void_p, wintypes.WORD,
                                ctypes.c_void_p)
_k32.EnumResourceNamesW.argtypes = [wintypes.HMODULE, ctypes.c_void_p, _ENUM_NAME, ctypes.c_void_p]
_k32.EnumResourceLanguagesW.argtypes = [wintypes.HMODULE, ctypes.c_void_p, ctypes.c_void_p, _ENUM_LANG, ctypes.c_void_p]
_k32.BeginUpdateResourceW.restype = wintypes.HANDLE
_k32.BeginUpdateResourceW.argtypes = [wintypes.LPCWSTR, wintypes.BOOL]
_k32.UpdateResourceW.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.LPCWSTR, wintypes.WORD, ctypes.c_void_p,
                                 wintypes.DWORD]
_k32.EndUpdateResourceW.argtypes = [wintypes.HANDLE, wintypes.BOOL]


def _open(exe):
    module = _k32.LoadLibraryExW(exe, None, LOAD_AS_DATA)
    if not module:
        raise OSError(ctypes.get_last_error(), "cannot open " + exe)
    return module


def icon_groups(exe):
    """Every icon group of the exe as (language, bytes), in the order Windows lists them."""
    module = _open(exe)
    groups = []

    def on_language(handle, kind, name, language, _):
        resource = _k32.FindResourceExW(handle, kind, name, language)
        size = _k32.SizeofResource(handle, resource)
        groups.append((language, ctypes.string_at(_k32.LockResource(_k32.LoadResource(handle, resource)), size)))
        return True

    language_callback = _ENUM_LANG(on_language)

    def on_name(handle, kind, name, _):
        _k32.EnumResourceLanguagesW(handle, kind, name, language_callback, None)
        return True

    try:
        _k32.EnumResourceNamesW(module, RT_GROUP_ICON, _ENUM_NAME(on_name), None)
    finally:
        _k32.FreeLibrary(module)
    return groups


def has_group(exe):
    """True when Windows finds the icon group GODOT_ICON in the exe, as the engine looks it up."""
    module = _open(exe)
    try:
        return bool(_k32.FindResourceW(module, GROUP_NAME, RT_GROUP_ICON))
    finally:
        _k32.FreeLibrary(module)


def fix(exe):
    """Adds the one icon group again as GODOT_ICON. Returns a line for the log; raises when it cannot."""
    if has_group(exe):
        return "ICON: %s has the icon group %s already, nothing changed" % (exe, GROUP_NAME)
    groups = icon_groups(exe)
    if len(groups) != 1:
        raise RuntimeError("%s has %d icon groups, expected exactly 1" % (exe, len(groups)))
    language, data = groups[0]
    buffer = ctypes.create_string_buffer(data, len(data))
    update = _k32.BeginUpdateResourceW(exe, False)
    if not update:
        raise OSError(ctypes.get_last_error(), "cannot open %s for writing" % exe)
    if not _k32.UpdateResourceW(update, RT_GROUP_ICON, GROUP_NAME, language, buffer, len(data)):
        error = ctypes.get_last_error()
        _k32.EndUpdateResourceW(update, True)
        raise OSError(error, "cannot add the icon group to " + exe)
    if not _k32.EndUpdateResourceW(update, False):
        raise OSError(ctypes.get_last_error(), "cannot write " + exe)
    if not has_group(exe):
        raise RuntimeError("%s still has no icon group %s after the update" % (exe, GROUP_NAME))
    return "ICON: added the icon group %s to %s (language %d, %d bytes)" % (GROUP_NAME, exe, language, len(data))


def main(argv):
    parser = argparse.ArgumentParser(description="Check or add the icon group GODOT_ICON in an exported exe.")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--check", metavar="EXE")
    mode.add_argument("--fix", metavar="EXE")
    args = parser.parse_args(argv)
    if args.fix:
        try:
            print(fix(args.fix))
        except (OSError, RuntimeError) as error:
            print("ICON FAILED: %s" % error)
            return 1
        return 0
    if has_group(args.check):
        print("ICON OK: %s has the icon group %s" % (args.check, GROUP_NAME))
        return 0
    print("ICON FAILED: %s has no icon group %s; the window shows the default Windows icon while loading"
          % (args.check, GROUP_NAME))
    return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
