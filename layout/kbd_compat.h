/*
 * kbd_compat.h - Self-contained Windows NT keyboard layout ABI definitions
 *
 * Compatible with Windows 10 / 11 (x86, WOW64 via BUILD_WOW6432, x64, ARM64)
 * without requiring the Windows Driver Kit (WDK).
 *
 * Reference: Windows Driver Kit kbd.h / win32k KBDTABLES ABI.
 */

#ifndef _KBD_COMPAT_H_
#define _KBD_COMPAT_H_

#define WIN32_LEAN_AND_MEAN
#include <windows.h>

#if defined(BUILD_WOW6432)
    #define KBD_LONG_POINTER __ptr64
#else
    #define KBD_LONG_POINTER
#endif

#if defined(_MSC_VER)
    #define ALLOC_SECTION_LDATA __declspec(allocate(".data"))
#else
    #define ALLOC_SECTION_LDATA
#endif

/* Keyboard layout version & locale flags */
#define KBD_VERSION         1
#define KLLF_ALTGR          0x00000001
#define KLLF_SHIFTLOCK      0x00000002
#define KLLF_LRM_RLM        0x00000004
#define KLLF_GLOBAL_ATTRS   0x00000002

/* Modifier bit flags */
#define KBDBASE             0x00
#define KBDSHIFT            0x01
#define KBDCTRL             0x02
#define KBDALT              0x04
#define KBDKANA             0x08
#define KBDROYA             0x10
#define KBDLOYA             0x20
#define KBDGRPSELTAP        0x80

/* Invalid shift-state sentinel */
#define SHFT_INVALID        0x0F

/* Special WCHAR sentinel values in VK_TO_WCHARS tables */
#define WCH_NONE            0xF000
#define WCH_DEAD            0xF001
#define WCH_LGTR            0xF002

/* VK_TO_WCHARS Attributes flags */
#define CAPLOK              0x01
#define SGCAPS              0x02
#define CAPLOKALTGR         0x04
#define KANALOK             0x08
#define GRPSELTAP           0x80

/* Scan-code to Virtual-Key flags */
#define KBDEXT              (USHORT)0x0100
#define KBDMULTIVK          (USHORT)0x0200
#define KBDSPECIAL          (USHORT)0x0400
#define KBDNUMPAD           (USHORT)0x0800
#define KBDUNICODE          (USHORT)0x1000
#define KBDINJECTEDVK       (USHORT)0x2000
#define KBDMAPPEDVK         (USHORT)0x4000
#define KBDBREAK            (USHORT)0x8000

#define _none_              0x00FF

/* Extra VK constants that may be missing in minimal headers */
#ifndef VK_ABNT_C1
#define VK_ABNT_C1          0xC1
#endif
#ifndef VK_ABNT_C2
#define VK_ABNT_C2          0xC2
#endif
#ifndef VK_OEM_WSCTRL
#define VK_OEM_WSCTRL       0xEE
#endif
#ifndef VK_OEM_CUSEL
#define VK_OEM_CUSEL        0xEF
#endif
#ifndef VK_OEM_ATTN
#define VK_OEM_ATTN         0xF0
#endif
#ifndef VK_OEM_FINISH
#define VK_OEM_FINISH       0xF1
#endif
#ifndef VK_OEM_COPY
#define VK_OEM_COPY         0xF2
#endif
#ifndef VK_OEM_AUTO
#define VK_OEM_AUTO         0xF3
#endif
#ifndef VK_OEM_ENLW
#define VK_OEM_ENLW         0xF4
#endif
#ifndef VK_OEM_BACKTAB
#define VK_OEM_BACKTAB      0xF5
#endif
#ifndef VK_OEM_JUMP
#define VK_OEM_JUMP         0xEA
#endif
#ifndef VK_OEM_PA1
#define VK_OEM_PA1          0xEB
#endif
#ifndef VK_OEM_PA2
#define VK_OEM_PA2          0xEC
#endif
#ifndef VK_OEM_PA3
#define VK_OEM_PA3          0xED
#endif
#ifndef VK_OEM_RESET
#define VK_OEM_RESET        0xE9
#endif

/* Dead-key entry flags */
#define DKF_DEAD            0x0001

#define DEADTRANS(ch, accent, comp, flags) \
    { MAKELONG((WORD)(ch), (WORD)(accent)), (WCHAR)(comp), (USHORT)(flags) }

/* -------------------------------------------------------------------------
 * Core Windows NT KBDTABLES structures (exact win32k ABI)
 * ------------------------------------------------------------------------- */

typedef struct {
    BYTE Vk;
    BYTE ModBits;
} VK_TO_BIT, * KBD_LONG_POINTER PVK_TO_BIT;

typedef struct {
    VK_TO_BIT * KBD_LONG_POINTER pVkToBit;
    WORD wMaxModBits;
    BYTE ModNumber[];
} MODIFIERS, * KBD_LONG_POINTER PMODIFIERS;

#define TYPEDEF_VK_TO_WCHARS(n) \
    typedef struct _VK_TO_WCHARS##n { \
        BYTE  VirtualKey; \
        BYTE  Attributes; \
        WCHAR wch[n]; \
    } VK_TO_WCHARS##n, * KBD_LONG_POINTER PVK_TO_WCHARS##n;

TYPEDEF_VK_TO_WCHARS(1)
TYPEDEF_VK_TO_WCHARS(2)
TYPEDEF_VK_TO_WCHARS(3)
TYPEDEF_VK_TO_WCHARS(4)
TYPEDEF_VK_TO_WCHARS(5)
TYPEDEF_VK_TO_WCHARS(6)
TYPEDEF_VK_TO_WCHARS(7)
TYPEDEF_VK_TO_WCHARS(8)
TYPEDEF_VK_TO_WCHARS(9)
TYPEDEF_VK_TO_WCHARS(10)

typedef struct _VK_TO_WCHAR_TABLE {
    PVK_TO_WCHARS1 pVkToWchars;
    BYTE nModifications;
    BYTE cbSize;
} VK_TO_WCHAR_TABLE, * KBD_LONG_POINTER PVK_TO_WCHAR_TABLE;

typedef struct {
    DWORD  dwBoth;       /* MAKELONG(base_ch, dead_ch) */
    WCHAR  wchComposed;
    USHORT uFlags;
} DEADKEY, * KBD_LONG_POINTER PDEADKEY;

typedef WCHAR * KBD_LONG_POINTER DEADKEY_LPWSTR;

typedef struct {
    BYTE vsc;
    WCHAR * KBD_LONG_POINTER pwsz;
} VSC_LPWSTR, * KBD_LONG_POINTER PVSC_LPWSTR;

typedef struct _VSC_VK {
    BYTE   Vsc;
    USHORT Vk;
} VSC_VK, * KBD_LONG_POINTER PVSC_VK;

#define TYPEDEF_LIGATURE(n) \
    typedef struct _LIGATURE##n { \
        BYTE  VirtualKey; \
        WORD  ModificationNumber; \
        WCHAR wch[n]; \
    } LIGATURE##n, * KBD_LONG_POINTER PLIGATURE##n;

TYPEDEF_LIGATURE(1)
TYPEDEF_LIGATURE(2)
TYPEDEF_LIGATURE(3)
TYPEDEF_LIGATURE(4)
TYPEDEF_LIGATURE(5)

typedef struct tagKbdLayer {
    /* Modifier keys */
    PMODIFIERS pCharModifiers;

    /* Characters */
    PVK_TO_WCHAR_TABLE pVkToWcharTable;

    /* Diacritics / Dead keys */
    PDEADKEY pDeadKey;

    /* Names of Keys */
    PVSC_LPWSTR pKeyNames;
    PVSC_LPWSTR pKeyNamesExt;
    DEADKEY_LPWSTR * KBD_LONG_POINTER pKeyNamesDead;

    /* Scan codes to Virtual Keys */
    USHORT * KBD_LONG_POINTER pusVSCtoVK;
    BYTE bMaxVSCtoVK;
    PVSC_VK pVSCtoVK_E0;
    PVSC_VK pVSCtoVK_E1;

    /* Locale-specific special processing */
    DWORD fLocaleFlags;

    /* Ligatures */
    BYTE nLgMax;
    BYTE cbLgEntry;
    PLIGATURE1 pLigature;

    /* Keyboard type and subtype */
    DWORD dwType;
    DWORD dwSubType;
} KBDTABLES, * KBD_LONG_POINTER PKBDTABLES;

#endif /* _KBD_COMPAT_H_ */
