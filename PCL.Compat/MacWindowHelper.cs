// SPDX-License-Identifier: Apache-2.0
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MeloongCore.Compat;

/// <summary>
/// macOS 窗口检测：通过 CoreGraphics 的窗口列表判断某个进程是否已经显示窗口。
/// <para/>只读取窗口的所属进程与层级，不读取标题，因此不需要“屏幕录制”权限。
/// 任何失败都返回 false，由调用方退回日志进度与运行时长判断。
/// </summary>
[SupportedOSPlatform("macos")]
public static class MacWindowHelper {

    private const string CoreGraphicsPath = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundationPath = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    // kCGWindowListOptionOnScreenOnly
    private const uint ListOnScreenOnly = 1;
    // kCGNullWindowID
    private const uint NullWindowId = 0;
    // kCFStringEncodingUTF8
    private const uint EncodingUtf8 = 0x08000100;
    // kCFNumberIntType
    private const int NumberIntType = 9;

    [DllImport(CoreGraphicsPath)]
    private static extern IntPtr CGWindowListCopyWindowInfo(uint option, uint relativeToWindow);

    [DllImport(CoreFoundationPath)]
    private static extern long CFArrayGetCount(IntPtr array);

    [DllImport(CoreFoundationPath)]
    private static extern IntPtr CFArrayGetValueAtIndex(IntPtr array, long index);

    [DllImport(CoreFoundationPath)]
    private static extern IntPtr CFDictionaryGetValue(IntPtr dict, IntPtr key);

    [DllImport(CoreFoundationPath, CharSet = CharSet.Ansi)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string value, uint encoding);

    [DllImport(CoreFoundationPath)]
    private static extern bool CFNumberGetValue(IntPtr number, int type, out int value);

    [DllImport(CoreFoundationPath)]
    private static extern void CFRelease(IntPtr cf);

    private static bool _unavailable;

    /// <summary>
    /// 该进程当前是否至少显示了一个普通层级的窗口。
    /// </summary>
    public static bool HasVisibleWindow(int processId) {
        if (!OperatingSystem.IsMacOS() || processId <= 0 || _unavailable) return false;
        var list = IntPtr.Zero;
        var pidKey = IntPtr.Zero;
        var layerKey = IntPtr.Zero;
        try {
            pidKey = CFStringCreateWithCString(IntPtr.Zero, "kCGWindowOwnerPID", EncodingUtf8);
            layerKey = CFStringCreateWithCString(IntPtr.Zero, "kCGWindowLayer", EncodingUtf8);
            if (pidKey == IntPtr.Zero || layerKey == IntPtr.Zero) return false;

            list = CGWindowListCopyWindowInfo(ListOnScreenOnly, NullWindowId);
            if (list == IntPtr.Zero) return false;

            var count = CFArrayGetCount(list);
            for (long i = 0; i < count; i++) {
                var dict = CFArrayGetValueAtIndex(list, i);
                if (dict == IntPtr.Zero) continue;
                if (!TryGetInt(dict, pidKey, out var ownerPid) || ownerPid != processId) continue;
                // 只要普通窗口（layer 0），跳过菜单栏、Dock、提示框等
                if (!TryGetInt(dict, layerKey, out var layer) || layer != 0) continue;
                return true;
            }
            return false;
        } catch {
            // 平台不支持或符号缺失时不再重试
            _unavailable = true;
            return false;
        } finally {
            if (list != IntPtr.Zero) CFRelease(list);
            if (pidKey != IntPtr.Zero) CFRelease(pidKey);
            if (layerKey != IntPtr.Zero) CFRelease(layerKey);
        }
    }

    private static bool TryGetInt(IntPtr dict, IntPtr key, out int value) {
        value = 0;
        var number = CFDictionaryGetValue(dict, key);
        if (number == IntPtr.Zero) return false;
        return CFNumberGetValue(number, NumberIntType, out value);
    }
}
