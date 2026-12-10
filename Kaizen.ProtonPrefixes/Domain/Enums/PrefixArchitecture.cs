// Why: Defines the Windows CPU/ABI modes supported by Wine/Proton prefixes so callers avoid magic strings like "win64".

namespace Kaizen.ProtonPrefixes.Domain.Enums;

/// <summary>
/// Represents the Windows architecture configured inside a prefix.
/// </summary>
public enum PrefixArchitecture
{
    /// <summary>
    /// Architecture could not be determined (for example, uninitialized prefix or missing <c>system.reg</c>).
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// 32-bit Windows prefix (<c>#arch=win32</c>).
    /// </summary>
    Win32 = 1,

    /// <summary>
    /// 64-bit Windows prefix (<c>#arch=win64</c>).
    /// </summary>
    Win64 = 2,

    /// <summary>
    /// Wine WoW64 mode (<c>PROTON_USE_WOW64=1</c> / <c>WINEARCH=wow64</c>).
    /// </summary>
    Wow64 = 3
}
