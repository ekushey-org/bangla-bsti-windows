#!/usr/bin/env python3
"""
klc_to_c.py - Convert a Windows MSKLC (.klc) keyboard layout into native C
source (kbdbsti.c) and Win32 VERSIONINFO resource (kbdbsti.rc) for MSVC builds
targeting x86, WOW64 (BUILD_WOW6432), x64, and ARM64.

Usage:
    python scripts/klc_to_c.py layout/Jatiya.klc build/generated --verify
"""

import argparse
import re
import sys
from pathlib import Path


def read_klc_text(path: Path) -> str:
    raw = path.read_bytes()
    if raw.startswith(b"\xff\xfe") or raw.startswith(b"\xfe\xff"):
        return raw.decode("utf-16")
    if raw.startswith(b"\xef\xbb\xbf"):
        return raw.decode("utf-8-sig")
    try:
        return raw.decode("utf-8")
    except UnicodeDecodeError:
        return raw.decode("utf-16-le")


def strip_comment(line: str) -> str:
    in_quotes = False
    for i, ch in enumerate(line):
        if ch == '"':
            in_quotes = not in_quotes
        elif not in_quotes:
            if ch == ";":
                return line[:i].strip()
            if ch == "/" and i + 1 < len(line) and line[i + 1] == "/":
                return line[:i].strip()
    return line.strip()


def vk_to_c(vk_name: str) -> str:
    vk_name = vk_name.strip()
    if len(vk_name) == 1 and vk_name.isalnum():
        return f"'{vk_name.upper()}'"
    if vk_name.startswith("VK_"):
        return vk_name
    return f"VK_{vk_name}"


def c_wide_escape(text: str) -> str:
    out = []
    for ch in text:
        code = ord(ch)
        if ch == "\\":
            out.append("\\\\")
        elif ch == '"':
            out.append('\\"')
        elif 0x20 <= code <= 0x7E:
            out.append(ch)
        else:
            out.append(f"\\x{code:04x}")
    return "".join(out)


def parse_klc(path: Path) -> dict:
    text = read_klc_text(path)
    data = {
        "kbd_name": "",
        "kbd_desc": "",
        "copyright": "",
        "company": "",
        "locale_name": "",
        "locale_id": "",
        "version": "1.0",
        "attributes": [],
        "shiftstates": [],
        "layout": [],
        "ligatures": [],
        "deadkeys": {},
        "keynames": [],
        "keynames_ext": [],
        "keynames_dead": [],
        "descriptions": {},
        "languagenames": {},
    }

    section = None
    current_dead = None

    for raw_line in text.splitlines():
        line = strip_comment(raw_line)
        if not line:
            continue

        m = re.match(r'^KBD\s+(\S+)\s+"([^"]*)"$', line)
        if m:
            data["kbd_name"], data["kbd_desc"] = m.group(1), m.group(2)
            section = None
            continue
        m = re.match(r'^COPYRIGHT\s+"([^"]*)"$', line)
        if m:
            data["copyright"] = m.group(1)
            continue
        m = re.match(r'^COMPANY\s+"([^"]*)"$', line)
        if m:
            data["company"] = m.group(1)
            continue
        m = re.match(r'^LOCALENAME\s+"([^"]*)"$', line)
        if m:
            data["locale_name"] = m.group(1)
            continue
        m = re.match(r'^LOCALEID\s+"([^"]*)"$', line)
        if m:
            data["locale_id"] = m.group(1)
            continue
        m = re.match(r"^VERSION\s+(\S+)$", line)
        if m:
            data["version"] = m.group(1)
            continue

        upper = line.upper()
        if upper in (
            "ATTRIBUTES",
            "SHIFTSTATE",
            "LAYOUT",
            "LIGATURE",
            "KEYNAME",
            "KEYNAME_EXT",
            "KEYNAME_DEAD",
            "DESCRIPTIONS",
            "LANGUAGENAMES",
            "ENDKBD",
        ):
            section = upper
            current_dead = None
            continue

        m = re.match(r"^DEADKEY\s+([0-9A-Fa-f]{4})$", line)
        if m:
            section = "DEADKEY"
            current_dead = int(m.group(1), 16)
            data["deadkeys"].setdefault(current_dead, [])
            continue

        if section == "ATTRIBUTES":
            data["attributes"].append(line.strip())
        elif section == "SHIFTSTATE":
            data["shiftstates"].append(int(line.split()[0]))
        elif section == "LAYOUT":
            parts = line.split()
            sc = int(parts[0], 16)
            vk = parts[1]
            cap = int(parts[2], 16)
            states = parts[3:]
            if len(states) != len(data["shiftstates"]):
                raise ValueError(
                    f"Layout row SC={parts[0]} VK={vk} has {len(states)} states, "
                    f"expected {len(data['shiftstates'])}"
                )
            data["layout"].append(
                {"sc": sc, "vk": vk, "cap": cap, "states": states}
            )
        elif section == "LIGATURE":
            parts = line.split()
            vk = parts[0]
            mod = int(parts[1])
            chars = [int(x, 16) for x in parts[2:]]
            data["ligatures"].append({"vk": vk, "mod": mod, "chars": chars})
        elif section == "DEADKEY":
            parts = line.split()
            base = int(parts[0], 16)
            comp = int(parts[1], 16)
            data["deadkeys"][current_dead].append((base, comp))
        elif section in ("KEYNAME", "KEYNAME_EXT"):
            m = re.match(r'^([0-9A-Fa-f]{2})\s+(?:"([^"]*)"|(\S+))$', line)
            if m:
                sc = int(m.group(1), 16)
                name = m.group(2) if m.group(2) is not None else m.group(3)
                if name == "<00>":
                    continue
                target = "keynames" if section == "KEYNAME" else "keynames_ext"
                data[target].append((sc, name))
        elif section == "KEYNAME_DEAD":
            m = re.match(r'^([0-9A-Fa-f]{4})\s+"([^"]*)"$', line)
            if m:
                data["keynames_dead"].append((int(m.group(1), 16), m.group(2)))
        elif section == "DESCRIPTIONS":
            m = re.match(r"^([0-9A-Fa-f]{4})\s+(.+)$", line)
            if m:
                data["descriptions"][m.group(1).upper()] = m.group(2).strip()
        elif section == "LANGUAGENAMES":
            m = re.match(r"^([0-9A-Fa-f]{4})\s+(.+)$", line)
            if m:
                data["languagenames"][m.group(1).upper()] = m.group(2).strip()

    return data


def decode_state_token(token: str):
    """Return (c_expr, dead_char_or_None)."""
    if token == "-1":
        return ("WCH_NONE", None)
    if token == "%%":
        return ("WCH_LGTR", None)
    if token.endswith("@"):
        code = int(token[:-1], 16)
        return ("WCH_DEAD", code)
    if len(token) == 1:
        return (f"0x{ord(token):04x}", None)
    code = int(token, 16)
    return (f"0x{code:04x}", None)


def build_cap_attrs(cap: int) -> str:
    flags = []
    if cap & 1:
        flags.append("CAPLOK")
    if cap & 2:
        flags.append("SGCAPS")
    if cap & 4:
        flags.append("CAPLOKALTGR")
    return " | ".join(flags) if flags else "0"


def generate_c(data: dict) -> str:
    n_states = len(data["shiftstates"])
    max_mod_bits = max(data["shiftstates"])
    mod_numbers = []
    for bits in range(max_mod_bits + 1):
        if bits in data["shiftstates"]:
            mod_numbers.append(str(data["shiftstates"].index(bits)))
        else:
            mod_numbers.append("SHFT_INVALID")

    sc_map = {
        0x00: "_none_",
        0x01: "VK_ESCAPE",
        0x02: "'1'", 0x03: "'2'", 0x04: "'3'", 0x05: "'4'", 0x06: "'5'",
        0x07: "'6'", 0x08: "'7'", 0x09: "'8'", 0x0A: "'9'", 0x0B: "'0'",
        0x0C: "VK_OEM_MINUS", 0x0D: "VK_OEM_PLUS",
        0x0E: "VK_BACK", 0x0F: "VK_TAB",
        0x10: "'Q'", 0x11: "'W'", 0x12: "'E'", 0x13: "'R'", 0x14: "'T'",
        0x15: "'Y'", 0x16: "'U'", 0x17: "'I'", 0x18: "'O'", 0x19: "'P'",
        0x1A: "VK_OEM_4", 0x1B: "VK_OEM_6",
        0x1C: "VK_RETURN", 0x1D: "VK_LCONTROL",
        0x1E: "'A'", 0x1F: "'S'", 0x20: "'D'", 0x21: "'F'", 0x22: "'G'",
        0x23: "'H'", 0x24: "'J'", 0x25: "'K'", 0x26: "'L'",
        0x27: "VK_OEM_1", 0x28: "VK_OEM_7", 0x29: "VK_OEM_3",
        0x2A: "VK_LSHIFT", 0x2B: "VK_OEM_5",
        0x2C: "'Z'", 0x2D: "'X'", 0x2E: "'C'", 0x2F: "'V'", 0x30: "'B'",
        0x31: "'N'", 0x32: "'M'",
        0x33: "VK_OEM_COMMA", 0x34: "VK_OEM_PERIOD", 0x35: "VK_OEM_2",
        0x36: "VK_RSHIFT | KBDEXT",
        0x37: "VK_MULTIPLY | KBDMULTIVK",
        0x38: "VK_LMENU",
        0x39: "VK_SPACE",
        0x3A: "VK_CAPITAL",
        0x3B: "VK_F1", 0x3C: "VK_F2", 0x3D: "VK_F3", 0x3E: "VK_F4",
        0x3F: "VK_F5", 0x40: "VK_F6", 0x41: "VK_F7", 0x42: "VK_F8",
        0x43: "VK_F9", 0x44: "VK_F10",
        0x45: "VK_NUMLOCK | KBDEXT | KBDMULTIVK",
        0x46: "VK_SCROLL | KBDMULTIVK",
        0x47: "VK_HOME | KBDSPECIAL | KBDNUMPAD",
        0x48: "VK_UP | KBDSPECIAL | KBDNUMPAD",
        0x49: "VK_PRIOR | KBDSPECIAL | KBDNUMPAD",
        0x4A: "VK_SUBTRACT",
        0x4B: "VK_LEFT | KBDSPECIAL | KBDNUMPAD",
        0x4C: "VK_CLEAR | KBDSPECIAL | KBDNUMPAD",
        0x4D: "VK_RIGHT | KBDSPECIAL | KBDNUMPAD",
        0x4E: "VK_ADD",
        0x4F: "VK_END | KBDSPECIAL | KBDNUMPAD",
        0x50: "VK_DOWN | KBDSPECIAL | KBDNUMPAD",
        0x51: "VK_NEXT | KBDSPECIAL | KBDNUMPAD",
        0x52: "VK_INSERT | KBDSPECIAL | KBDNUMPAD",
        0x53: "VK_DELETE | KBDSPECIAL | KBDNUMPAD",
        0x54: "VK_SNAPSHOT",
        0x55: "_none_",
        0x56: "VK_OEM_102",
        0x57: "VK_F11", 0x58: "VK_F12",
        0x59: "VK_CLEAR",
        0x5A: "VK_OEM_WSCTRL", 0x5B: "VK_OEM_FINISH", 0x5C: "VK_OEM_JUMP",
        0x5D: "VK_EREOF", 0x5E: "VK_OEM_BACKTAB", 0x5F: "VK_OEM_AUTO",
        0x60: "_none_", 0x61: "_none_",
        0x62: "VK_ZOOM", 0x63: "VK_HELP",
        0x64: "VK_F13", 0x65: "VK_F14", 0x66: "VK_F15", 0x67: "VK_F16",
        0x68: "VK_F17", 0x69: "VK_F18", 0x6A: "VK_F19", 0x6B: "VK_F20",
        0x6C: "VK_F21", 0x6D: "VK_F22", 0x6E: "VK_F23",
        0x6F: "VK_OEM_PA3", 0x70: "_none_", 0x71: "VK_OEM_RESET",
        0x72: "_none_", 0x73: "VK_ABNT_C1", 0x74: "_none_", 0x75: "_none_",
        0x76: "VK_F24", 0x77: "_none_", 0x78: "_none_", 0x79: "_none_",
        0x7A: "_none_", 0x7B: "VK_OEM_PA1", 0x7C: "VK_TAB",
        0x7D: "_none_", 0x7E: "VK_ABNT_C2",
    }

    for entry in data["layout"]:
        if entry["sc"] == 0x53 and entry["vk"] == "DECIMAL":
            continue
        sc_map[entry["sc"]] = vk_to_c(entry["vk"])

    aus_vk_lines = []
    for row_start in range(0, 0x7F, 8):
        chunk = [sc_map.get(sc, "_none_") for sc in range(row_start, min(row_start + 8, 0x7F))]
        aus_vk_lines.append(f"    /* 0x{row_start:02x} */ " + ", ".join(chunk) + ",")

    layout_rows = []
    for entry in data["layout"]:
        vk_c = vk_to_c(entry["vk"])
        attrs = build_cap_attrs(entry["cap"])
        decoded = [decode_state_token(t) for t in entry["states"]]
        wch_vals = [x[0] for x in decoded]
        dead_vals = [x[1] for x in decoded]
        layout_rows.append(
            f"    {{ {vk_c:<14}, {attrs:<4}, {{ {', '.join(wch_vals)} }} }},"
        )
        if any(d is not None for d in dead_vals):
            dead_row = [f"0x{d:04x}" if d is not None else "WCH_NONE" for d in dead_vals]
            layout_rows.append(
                f"    {{ {'0xff':<14}, {'0':<4}, {{ {', '.join(dead_row)} }} }},"
            )

    dead_lines = []
    for accent, pairs in data["deadkeys"].items():
        for base, comp in pairs:
            dead_lines.append(
                f"    DEADTRANS(0x{base:04x}, 0x{accent:04x}, 0x{comp:04x}, 0x0000),"
            )

    max_lg = max((len(lg["chars"]) for lg in data["ligatures"]), default=0)
    lg_lines = []
    for lg in data["ligatures"]:
        vk_c = vk_to_c(lg["vk"])
        padded = [f"0x{c:04x}" for c in lg["chars"]] + ["WCH_NONE"] * (max_lg - len(lg["chars"]))
        lg_lines.append(
            f"    {{ {vk_c:<10}, {lg['mod']}, {{ {', '.join(padded)} }} }},"
        )

    kn_lines = [
        f'    {{ 0x{sc:02x}, L"{c_wide_escape(name)}" }},' for sc, name in data["keynames"]
    ]
    kn_ext_lines = [
        f'    {{ 0x{sc:02x}, L"{c_wide_escape(name)}" }},' for sc, name in data["keynames_ext"]
    ]
    kn_dead_lines = [
        f'    L"\\x{code:04x}" L"{c_wide_escape(name)}",' for code, name in data["keynames_dead"]
    ]

    locale_flags = []
    if "ALTGR" in data["attributes"]:
        locale_flags.append("KLLF_ALTGR")
    if "SHIFTLOCK" in data["attributes"]:
        locale_flags.append("KLLF_SHIFTLOCK")
    if "LRM_RLM" in data["attributes"]:
        locale_flags.append("KLLF_LRM_RLM")
    flags_expr = " | ".join(locale_flags) if locale_flags else "0"

    nl = "\n"
    zeros_n = ", ".join(["0"] * n_states)
    zeros_lg = ", ".join(["0"] * max_lg)

    return f"""/*
 * kbdbsti.c - Auto-generated from layout/Jatiya.klc by scripts/klc_to_c.py
 *
 * Layout:    {data["kbd_desc"]} ({data["descriptions"].get("0409", data["kbd_name"])})
 * Standard:  {data["copyright"]}
 * Locale:    {data["locale_name"]} ({data["locale_id"]})
 * Publisher: {data["company"]}
 *
 * DO NOT EDIT BY HAND. Modify layout/Jatiya.klc and re-run scripts/klc_to_c.py.
 */

#include "kbd_compat.h"

#pragma data_seg(".data")

/* -------------------------------------------------------------------------
 * 1. Physical Scan Code to Virtual-Key Mapping (101/102-key US geometry)
 * ------------------------------------------------------------------------- */
static ALLOC_SECTION_LDATA USHORT ausVK[] = {{
{nl.join(aus_vk_lines)}
}};

static ALLOC_SECTION_LDATA VSC_VK aE0VscToVk[] = {{
    {{ 0x10, VK_MEDIA_PREV_TRACK | KBDEXT }},
    {{ 0x19, VK_MEDIA_NEXT_TRACK | KBDEXT }},
    {{ 0x1D, VK_RCONTROL         | KBDEXT }},
    {{ 0x20, VK_VOLUME_MUTE      | KBDEXT }},
    {{ 0x21, VK_LAUNCH_APP2      | KBDEXT }},
    {{ 0x22, VK_MEDIA_PLAY_PAUSE | KBDEXT }},
    {{ 0x24, VK_MEDIA_STOP       | KBDEXT }},
    {{ 0x2E, VK_VOLUME_DOWN      | KBDEXT }},
    {{ 0x30, VK_VOLUME_UP        | KBDEXT }},
    {{ 0x32, VK_BROWSER_HOME     | KBDEXT }},
    {{ 0x35, VK_DIVIDE           | KBDEXT }},
    {{ 0x37, VK_SNAPSHOT         | KBDEXT }},
    {{ 0x38, VK_RMENU            | KBDEXT }},
    {{ 0x47, VK_HOME             | KBDEXT }},
    {{ 0x48, VK_UP               | KBDEXT }},
    {{ 0x49, VK_PRIOR            | KBDEXT }},
    {{ 0x4B, VK_LEFT             | KBDEXT }},
    {{ 0x4D, VK_RIGHT            | KBDEXT }},
    {{ 0x4F, VK_END              | KBDEXT }},
    {{ 0x50, VK_DOWN             | KBDEXT }},
    {{ 0x51, VK_NEXT             | KBDEXT }},
    {{ 0x52, VK_INSERT           | KBDEXT }},
    {{ 0x53, VK_DELETE           | KBDEXT }},
    {{ 0x5B, VK_LWIN             | KBDEXT }},
    {{ 0x5C, VK_RWIN             | KBDEXT }},
    {{ 0x5D, VK_APPS             | KBDEXT }},
    {{ 0x5F, VK_SLEEP            | KBDEXT }},
    {{ 0x65, VK_BROWSER_SEARCH   | KBDEXT }},
    {{ 0x66, VK_BROWSER_FAVORITES| KBDEXT }},
    {{ 0x67, VK_BROWSER_REFRESH  | KBDEXT }},
    {{ 0x68, VK_BROWSER_STOP     | KBDEXT }},
    {{ 0x69, VK_BROWSER_FORWARD  | KBDEXT }},
    {{ 0x6A, VK_BROWSER_BACK     | KBDEXT }},
    {{ 0x6B, VK_LAUNCH_APP1      | KBDEXT }},
    {{ 0x6C, VK_LAUNCH_MAIL      | KBDEXT }},
    {{ 0x6D, VK_LAUNCH_MEDIA_SELECT | KBDEXT }},
    {{ 0x1C, VK_RETURN           | KBDEXT }},
    {{ 0x46, VK_CANCEL           | KBDEXT }},
    {{ 0,    0 }}
}};

static ALLOC_SECTION_LDATA VSC_VK aE1VscToVk[] = {{
    {{ 0x1D, VK_PAUSE }},
    {{ 0,    0 }}
}};

/* -------------------------------------------------------------------------
 * 2. Modifier Keys & Shift States
 * ------------------------------------------------------------------------- */
static ALLOC_SECTION_LDATA VK_TO_BIT aVkToBits[] = {{
    {{ VK_SHIFT,   KBDSHIFT }},
    {{ VK_CONTROL, KBDCTRL  }},
    {{ VK_MENU,    KBDALT   }},
    {{ 0,          0        }}
}};

static ALLOC_SECTION_LDATA MODIFIERS CharModifiers = {{
    &aVkToBits[0],
    {max_mod_bits},
    {{
        {", ".join(mod_numbers)}
    }}
}};

/* -------------------------------------------------------------------------
 * 3. Virtual-Key to Unicode Character Tables
 * ------------------------------------------------------------------------- */
static ALLOC_SECTION_LDATA VK_TO_WCHARS1 aVkToWch1[] = {{
    {{ VK_NUMPAD0, 0, {{ '0' }} }},
    {{ VK_NUMPAD1, 0, {{ '1' }} }},
    {{ VK_NUMPAD2, 0, {{ '2' }} }},
    {{ VK_NUMPAD3, 0, {{ '3' }} }},
    {{ VK_NUMPAD4, 0, {{ '4' }} }},
    {{ VK_NUMPAD5, 0, {{ '5' }} }},
    {{ VK_NUMPAD6, 0, {{ '6' }} }},
    {{ VK_NUMPAD7, 0, {{ '7' }} }},
    {{ VK_NUMPAD8, 0, {{ '8' }} }},
    {{ VK_NUMPAD9, 0, {{ '9' }} }},
    {{ 0,          0, {{ 0   }} }}
}};

static ALLOC_SECTION_LDATA VK_TO_WCHARS2 aVkToWch2[] = {{
    {{ VK_TAB,      0, {{ 0x0009, 0x0009 }} }},
    {{ VK_ADD,      0, {{ '+',    '+'    }} }},
    {{ VK_DIVIDE,   0, {{ '/',    '/'    }} }},
    {{ VK_MULTIPLY, 0, {{ '*',    '*'    }} }},
    {{ VK_SUBTRACT, 0, {{ '-',    '-'    }} }},
    {{ 0,           0, {{ 0,      0      }} }}
}};

static ALLOC_SECTION_LDATA VK_TO_WCHARS3 aVkToWch3[] = {{
    {{ VK_BACK,   0, {{ 0x0008, 0x0008, 0x007f }} }},
    {{ VK_ESCAPE, 0, {{ 0x001b, 0x001b, 0x001b }} }},
    {{ VK_RETURN, 0, {{ 0x000d, 0x000d, 0x000a }} }},
    {{ VK_CANCEL, 0, {{ 0x0003, 0x0003, 0x0003 }} }},
    {{ 0,         0, {{ 0,      0,      0      }} }}
}};

static ALLOC_SECTION_LDATA VK_TO_WCHARS{n_states} aVkToWch{n_states}[] = {{
{nl.join(layout_rows)}
    {{ 0, 0, {{ {zeros_n} }} }}
}};

static ALLOC_SECTION_LDATA VK_TO_WCHAR_TABLE aVkToWcharTable[] = {{
    {{ (PVK_TO_WCHARS1)aVkToWch{n_states}, {n_states}, sizeof(aVkToWch{n_states}[0]) }},
    {{ (PVK_TO_WCHARS1)aVkToWch3, 3, sizeof(aVkToWch3[0]) }},
    {{ (PVK_TO_WCHARS1)aVkToWch2, 2, sizeof(aVkToWch2[0]) }},
    {{ (PVK_TO_WCHARS1)aVkToWch1, 1, sizeof(aVkToWch1[0]) }},
    {{ NULL, 0, 0 }}
}};

/* -------------------------------------------------------------------------
 * 4. Dead-Key Table (G = U+09CD BENGALI SIGN VIRAMA)
 * ------------------------------------------------------------------------- */
static ALLOC_SECTION_LDATA DEADKEY aDeadKey[] = {{
{nl.join(dead_lines)}
    {{ 0, 0, 0 }}
}};

/* -------------------------------------------------------------------------
 * 5. Multi-Character Ligature Table (LIGATURE{max_lg})
 * ------------------------------------------------------------------------- */
static ALLOC_SECTION_LDATA LIGATURE{max_lg} aLigature[] = {{
{nl.join(lg_lines)}
    {{ 0, 0, {{ {zeros_lg} }} }}
}};

/* -------------------------------------------------------------------------
 * 6. Key Names
 * ------------------------------------------------------------------------- */
static ALLOC_SECTION_LDATA VSC_LPWSTR aKeyNames[] = {{
{nl.join(kn_lines)}
    {{ 0, NULL }}
}};

static ALLOC_SECTION_LDATA VSC_LPWSTR aKeyNamesExt[] = {{
{nl.join(kn_ext_lines)}
    {{ 0, NULL }}
}};

static ALLOC_SECTION_LDATA DEADKEY_LPWSTR aKeyNamesDead[] = {{
{nl.join(kn_dead_lines)}
    NULL
}};

/* -------------------------------------------------------------------------
 * 7. Root KBDTABLES Descriptor
 * ------------------------------------------------------------------------- */
static ALLOC_SECTION_LDATA KBDTABLES KbdTables = {{
    &CharModifiers,
    aVkToWcharTable,
    aDeadKey,
    aKeyNames,
    aKeyNamesExt,
    aKeyNamesDead,
    ausVK,
    (BYTE)(sizeof(ausVK) / sizeof(ausVK[0])),
    aE0VscToVk,
    aE1VscToVk,
    MAKELONG({flags_expr}, KBD_VERSION),
    {max_lg},
    (BYTE)sizeof(aLigature[0]),
    (PLIGATURE1)aLigature,
    0,
    0
}};

#pragma data_seg()

PKBDTABLES KbdLayerDescriptor(VOID)
{{
    return &KbdTables;
}}
"""


def generate_rc(data: dict) -> str:
    desc = data["descriptions"].get("0409", "Jatiya BSTI")
    return f"""#include <winresrc.h>

LANGUAGE LANG_ENGLISH, SUBLANG_ENGLISH_US

VS_VERSION_INFO VERSIONINFO
 FILEVERSION 1,0,0,0
 PRODUCTVERSION 1,0,0,0
 FILEFLAGSMASK 0x3fL
 FILEFLAGS 0x0L
 FILEOS VOS_NT_WINDOWS32
 FILETYPE VFT_DLL
 FILESUBTYPE VFT2_DRV_KEYBOARD
BEGIN
    BLOCK "StringFileInfo"
    BEGIN
        BLOCK "040904b0"
        BEGIN
            VALUE "CompanyName", "{data["company"]}\\0"
            VALUE "FileDescription", "{desc} Keyboard Layout (BDS 1738:2018)\\0"
            VALUE "FileVersion", "1.0.0.0\\0"
            VALUE "InternalName", "kbdbsti.dll\\0"
            VALUE "LegalCopyright", "{data["copyright"]}\\0"
            VALUE "OriginalFilename", "kbdbsti.dll\\0"
            VALUE "ProductName", "{data["kbd_desc"]}\\0"
            VALUE "ProductVersion", "1.0.0.0\\0"
        END
    END
    BLOCK "VarFileInfo"
    BEGIN
        VALUE "Translation", 0x0409, 1200
    END
END
"""


def verify_generated(data: dict, c_text: str) -> None:
    for entry in data["layout"]:
        vk_c = vk_to_c(entry["vk"])
        decoded = [decode_state_token(t) for t in entry["states"]]
        expected_vals = ", ".join(x[0] for x in decoded)
        if expected_vals not in c_text:
            raise AssertionError(f"Missing layout row for {vk_c}: {expected_vals}")

    layout_by_vk = {e["vk"]: e for e in data["layout"]}
    for lg in data["ligatures"]:
        row = layout_by_vk.get(lg["vk"])
        if not row:
            raise AssertionError(f"Ligature VK {lg['vk']} not found in LAYOUT")
        if row["states"][lg["mod"]] != "%%":
            raise AssertionError(
                f"Ligature VK {lg['vk']} mod {lg['mod']} does not match %% in LAYOUT"
            )
        seq = ", ".join(f"0x{c:04x}" for c in lg["chars"])
        if seq not in c_text:
            raise AssertionError(f"Missing ligature {lg['vk']} mod {lg['mod']}: {seq}")

    total_dead = 0
    for accent, pairs in data["deadkeys"].items():
        for base, comp in pairs:
            needle = f"DEADTRANS(0x{base:04x}, 0x{accent:04x}, 0x{comp:04x}, 0x0000)"
            if needle not in c_text:
                raise AssertionError(f"Missing dead-key entry: {needle}")
            total_dead += 1

    if "ALTGR" in data["attributes"] and "KLLF_ALTGR" not in c_text:
        raise AssertionError("ALTGR attribute missing KLLF_ALTGR flag")

    print(
        f"VERIFIED: {len(data['layout'])} keys, {len(data['shiftstates'])} shift states, "
        f"{total_dead} dead-key transitions, {len(data['ligatures'])} ligatures "
        f"(max length {max(len(x['chars']) for x in data['ligatures'])})."
    )


def main() -> int:
    parser = argparse.ArgumentParser(description="Convert .klc to native Windows KBD C source")
    parser.add_argument("klc", type=Path, help="Input .klc file")
    parser.add_argument("outdir", type=Path, help="Output directory")
    parser.add_argument("--verify", action="store_true", help="Verify generated tables against .klc")
    args = parser.parse_args()

    data = parse_klc(args.klc)
    c_text = generate_c(data)
    rc_text = generate_rc(data)

    if args.verify:
        verify_generated(data, c_text)

    args.outdir.mkdir(parents=True, exist_ok=True)
    (args.outdir / "kbdbsti.c").write_text(c_text, encoding="utf-8", newline="\n")
    (args.outdir / "kbdbsti.rc").write_text(rc_text, encoding="utf-8", newline="\n")
    print(f"Generated {args.outdir / 'kbdbsti.c'} and {args.outdir / 'kbdbsti.rc'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
