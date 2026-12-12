// SPDX-License-Identifier: Apache-2.0
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.Input;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using MeloongCore.Extensions;

namespace MeloongCore.Compat;

/// <summary>
/// 文件与文件夹选择弹窗。保持原 MeloongCore.Wpf.Dialogs 的同步语义，内部用 <see cref="ModalityHost"/> 泵消息等待。
/// </summary>
public static class Dialogs {

    /// <summary>
    /// 手动指定弹窗所属的窗口；为 <c>null</c> 时自动取当前活动窗口。
    /// </summary>
    public static TopLevel? Owner { get; set; }

    /// <summary>测试用替身：设置后 SelectFolder 不再真正弹窗。</summary>
    public static Func<string, bool, string?, List<string>>? SelectFolderOverride { get; set; }

    /// <summary>是否有文件选择框正在打开，避免同时弹出多个。</summary>
    private static bool _pickerOpen;

    private sealed class PickerScope : IDisposable {
        public PickerScope() => _pickerOpen = true;
        public void Dispose() => _pickerOpen = false;
    }

    private static TopLevel? ResolveOwner() {
        if (Owner is { } manual) return manual;
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return null;
        foreach (var window in desktop.Windows) {
            if (window.IsActive) return window;
        }
        return desktop.MainWindow ?? desktop.Windows.FirstOrDefault();
    }

    /// <summary>
    /// 弹出 “保存” 弹窗，返回用户指定的路径，若取消则返回 <c>null</c>。
    /// <para/> <paramref name="filter"/> 中的扩展名不加 <c>.</c>。
    /// </summary>
    public static string? SaveFile(string title, string defaultFileName = "", string? defaultDirectory = null, IEnumerable<(string Extension, string Display)>? filter = null) {
        var owner = ResolveOwner();
        if (owner is null) {
            Logger.Warn("保存弹窗失败：当前没有可用窗口。");
            return null;
        }
        if (_pickerOpen) {
            Logger.Warn("已有文件选择框打开，忽略本次请求。");
            return null;
        }
        defaultDirectory = NormalizeStartDirectory(defaultDirectory) ?? NormalizeStartDirectory(GetRememberedDirectory?.Invoke(title));
        var filters = filter?.ToList();
        using (new PickerScope())
        using (ShowModalOverlay(owner)) {
            string? result = null;
            var portalAnswered = false;
            var xid = TryGetX11WindowId(owner);
            if (xid is not null) {
                var viaKdialog = ModalityHost.RunSync(
                    () => TryKdialogWithParentAsync("save", title, defaultDirectory, false, filters, xid), 300_000);
                if (viaKdialog is not null) {
                    if (viaKdialog.Count == 0) {
                        Logger.Info("保存弹窗被取消");
                        return null;
                    }
                    var saved = NormalizeLocalPath(viaKdialog[0]);
                    if (!string.IsNullOrEmpty(saved)) {
                        Logger.Info($"保存弹窗返回：{saved}");
                        return saved;
                    }
                }
            }

            try {
                var viaPortal = ModalityHost.RunSync(
                    () => PortalFileChooser.SaveFileAsync(owner, title, defaultDirectory, defaultFileName,
                        filters?.Select(f => new FilePickerFileType(f.Display) { Patterns = [$"*.{f.Extension}"] }).ToList()), 120_000);
                if (viaPortal is not null) {
                    if (viaPortal.Length == 0) {
                        Logger.Info("保存弹窗被取消");
                        return null;
                    }
                    var saved = NormalizeLocalPath(viaPortal[0]);
                    if (!string.IsNullOrEmpty(saved)) {
                        Logger.Info($"保存弹窗返回：{saved}");
                        return saved;
                    }
                }
            }
            catch (Exception ex) {
                Logger.Warn(ex, "自定义门户选择器不可用，改用 StorageProvider");
            }

            try {
                var file = ModalityHost.RunSync(() => SaveFileAsync(owner, title, defaultFileName, defaultDirectory, filters), 120_000);
                portalAnswered = true;   // 门户正常返回（可能是 null = 取消）
                result = file?.TryGetLocalPath();
            }
            catch (Exception ex) {
                Logger.Warn(ex, "系统文件选择门户不可用，改用 zenity / kdialog");
            }
            if (string.IsNullOrEmpty(result) && portalAnswered) {
                Logger.Info("保存弹窗被取消");
                return null;
            }
            if (string.IsNullOrEmpty(result)) {
                var native = ModalityHost.RunSync(() => TryNativePickerAsync("save", title, defaultDirectory, false, filters), 300_000);
                if (native is { Count: > 0 }) result = native[0];
            }
            if (!string.IsNullOrEmpty(result)) result = NormalizeLocalPath(result);
            if (string.IsNullOrEmpty(result) || !result.Contains(Path.DirectorySeparatorChar) ||
                !Directory.Exists(Path.GetDirectoryName(result))) {
                if (!string.IsNullOrEmpty(result)) Logger.Warn($"保存弹窗返回的路径无效：{result}");
                result = null;
            }
            if (string.IsNullOrEmpty(result)) return null;
            if (filters is { Count: > 0 } && !filters.Any(f => result.EndsWithF("." + f.Extension, true))) {
                result += "." + filters[0].Extension;
                Logger.Warn($"选择文件的返回无扩展名，将会手动添加，修改后为：{result}");
            }
            Logger.Info($"保存弹窗返回：{result}");
            RememberDirectory(title, result);
            return result;
        }
    }

    /// <summary>
    /// 弹出 “选择文件” 弹窗，返回用户选择的文件路径，若取消则返回空数组。
    /// <para/> 若使用扩展名 <paramref name="filter"/>，则扩展名不加 <c>.</c>。
    /// </summary>
    public static List<string> SelectFile(string title, bool multiselect, string? defaultDirectory = null, OneOf<IEnumerable<(string[] Extensions, string Display)>, string>? filter = null) {
        var owner = ResolveOwner();
        if (owner is null) {
            Logger.Warn("选择文件弹窗失败：当前没有可用窗口。");
            return [];
        }
        if (_pickerOpen) {
            Logger.Warn("已有文件选择框打开，忽略本次请求。");
            return [];
        }
        defaultDirectory = NormalizeStartDirectory(defaultDirectory) ?? NormalizeStartDirectory(GetRememberedDirectory?.Invoke(title));
        var types = BuildFileTypes(filter);
        //原生选择器（kdialog / zenity）只认扩展名列表，之前这里传 null，导致 Linux 上完全不做类型过滤
        var extensions = ToExtensionList(filter);
        using (new PickerScope())
        using (ShowModalOverlay(owner)) {
            var xid = TryGetX11WindowId(owner);
            if (xid is not null) {
                var viaKdialog = ModalityHost.RunSync(
                    () => TryKdialogWithParentAsync("open", title, defaultDirectory, multiselect, extensions, xid), 300_000);
                if (viaKdialog is not null) {
                    if (viaKdialog.Count == 0) {
                        Logger.Info("选择文件弹窗被取消");
                        return [];
                    }
                    var kdialogFiles = viaKdialog.Select(NormalizeLocalPath).Where(File.Exists).ToList();
                    if (kdialogFiles.Count > 0) {
                        Logger.Info($"选择文件弹窗返回：{string.Join(",", kdialogFiles)}");
                        RememberDirectory(title, kdialogFiles[0]);
                        return kdialogFiles;
                    }
                }
            }

            try {
                var viaPortal = ModalityHost.RunSync(
                    () => PortalFileChooser.OpenFileAsync(owner, title, defaultDirectory, multiselect, types), 120_000);
                if (viaPortal is not null) {
                    if (viaPortal.Length == 0) {
                        Logger.Info("选择文件弹窗被取消");
                        return [];
                    }
                    var portalFiles = viaPortal
                        .Select(f => NormalizeLocalPath(f))
                        .Where(f => !string.IsNullOrEmpty(f) && File.Exists(f))
                        .ToList();
                    if (portalFiles.Count > 0) {
                        Logger.Info($"选择文件弹窗返回：{string.Join(",", portalFiles)}");
                        RememberDirectory(title, portalFiles[0]);
                        return portalFiles;
                    }
                }
            }
            catch (Exception ex) {
                Logger.Warn(ex, "自定义门户选择器不可用，改用 StorageProvider");
            }

            try {
                var files = ModalityHost.RunSync(() => OpenFilesAsync(owner, title, multiselect, defaultDirectory, types), 120_000);
                if (files.Count == 0) {
                    Logger.Info("选择文件弹窗被取消");
                    return [];
                }
                var results = files
                    .Select(f => f.TryGetLocalPath())
                    .Where(f => !string.IsNullOrEmpty(f) && f!.Contains(Path.DirectorySeparatorChar))
                    .Select(f => NormalizeLocalPath(f!))
                    .Where(File.Exists)
                    .ToList();
                if (results.Count > 0) {
                    Logger.Info($"选择文件弹窗返回：{string.Join(",", results)}");
                    RememberDirectory(title, results[0]);
                    return results;
                }
                Logger.Warn("系统文件选择门户没有返回有效文件，改用 zenity / kdialog");
            }
            catch (Exception ex) {
                Logger.Warn(ex, "系统文件选择门户不可用，改用 zenity / kdialog");
            }
            var native = ModalityHost.RunSync(() => TryNativePickerAsync("open", title, defaultDirectory, multiselect, extensions), 300_000);
            if (native is null) {
                Logger.Warn("没有可用的文件选择器。");
                return [];
            }
            Logger.Info($"选择文件弹窗返回（原生）：{string.Join(",", native)}");
            if (native.Count > 0) RememberDirectory(title, native[0]);
            return native;
        }
    }

    /// <summary>
    /// 弹出 “选择文件夹” 弹窗，返回用户选择的文件夹路径（以分隔符结尾），若取消则返回空数组。
    /// </summary>
    public static List<string> SelectFolder(string title, bool multiselect, string? defaultDirectory = null) {
        if (SelectFolderOverride is { } stub) return stub(title, multiselect, defaultDirectory);
        var owner = ResolveOwner();
        if (owner is null) {
            Logger.Warn("选择文件夹弹窗失败：当前没有可用窗口。");
            return [];
        }
        if (_pickerOpen) {
            Logger.Warn("已有文件选择框打开，忽略本次请求。");
            return [];
        }
        defaultDirectory = NormalizeStartDirectory(defaultDirectory) ?? NormalizeStartDirectory(GetRememberedDirectory?.Invoke(title));
        // 整个选择过程都持有遮罩与单实例锁，避免窗口可点、或弹出两个选择框
        using (new PickerScope())
        using (ShowModalOverlay(owner)) {
            // 0) 有 X11 句柄时优先用 kdialog --attach：KDE 下门户对话框无法真正挂到父窗口
            var xid = TryGetX11WindowId(owner);
            if (xid is not null) {
                var viaKdialog = ModalityHost.RunSync(
                    () => TryKdialogWithParentAsync("folder", title, defaultDirectory, multiselect, null, xid), 300_000);
                if (viaKdialog is not null) {
                    if (viaKdialog.Count == 0) {
                        Logger.Info("选择文件夹弹窗被取消");
                        return [];
                    }
                    var kdialogResults = viaKdialog.Select(PathUtils.AddSlashSuffix).ToList();
                    Logger.Info($"选择文件夹弹窗返回：{string.Join(",", kdialogResults)}");
                    return kdialogResults;
                }
            }

            // 1) 系统文件选择门户（显式指定 parent 与 modal，交给窗口管理器处理变暗）
            try {
                var viaPortal = ModalityHost.RunSync(
                    () => PortalFileChooser.OpenFolderAsync(owner, title, defaultDirectory, multiselect), 120_000);
                if (viaPortal is not null) {
                    if (viaPortal.Length == 0) {
                        Logger.Info("选择文件夹弹窗被取消");
                        return [];
                    }
                    var portalResults = viaPortal
                        .Select(f => PathUtils.AddSlashSuffix(NormalizeLocalPath(f)))
                        .Where(Directory.Exists)
                        .ToList();
                    if (portalResults.Count > 0) {
                        Logger.Info($"选择文件夹弹窗返回：{string.Join(",", portalResults)}");
                        return portalResults;
                    }
                }
            }
            catch (Exception ex) {
                Logger.Warn(ex, "自定义门户选择器不可用，改用 StorageProvider");
            }

            // 2) Avalonia 的 StorageProvider（内部同样走门户）
            try {
                var folders = ModalityHost.RunSync(() => OpenFoldersAsync(owner, title, multiselect, defaultDirectory), 120_000);
                // 门户返回空集合 = 用户取消，直接结束，绝不能再弹第二个选择器
                if (folders.Count == 0) {
                    Logger.Info("选择文件夹弹窗被取消");
                    return [];
                }
                var results = folders
                    .Select(f => f.TryGetLocalPath())
                    .Where(f => !string.IsNullOrEmpty(f) && f!.Contains(Path.DirectorySeparatorChar))
                    .Select(f => PathUtils.AddSlashSuffix(NormalizeLocalPath(f!)))
                    .Where(f => Directory.Exists(f))
                    .ToList();
                // 门户返回空目录或无效路径（Avalonia 在部分桌面会返回 "~"）时继续走原生兜底
                if (results.Count > 0) {
                    Logger.Info($"选择文件夹弹窗返回：{string.Join(",", results)}");
                    return results;
                }
                Logger.Warn("系统文件选择门户没有返回有效目录，改用 zenity / kdialog");
            }
            catch (Exception ex) {
                Logger.Warn(ex, "系统文件选择门户不可用，改用 zenity / kdialog");
            }
            // 2) 原生工具兜底
            var native = ModalityHost.RunSync(() => TryNativePickerAsync("folder", title, defaultDirectory, multiselect), 300_000);
            if (native is null) {
                Logger.Warn("没有可用的文件夹选择器。");
                return [];
            }
            var nativeResults = native.Select(f => PathUtils.AddSlashSuffix(f)).ToList();
            Logger.Info($"选择文件夹弹窗返回（原生）：{string.Join(",", nativeResults)}");
            return nativeResults;
        }
    }


    /// <summary>
    /// Linux/BSD 下优先用系统原生的 zenity / kdialog 选择器：
    /// Avalonia 的 StorageProvider 依赖 xdg-desktop-portal，部分桌面/沙箱环境下会直接失败。
    /// 返回 null 表示没有可用的原生工具，需要退回 StorageProvider。
    /// </summary>
    private static async Task<List<string>?> TryNativePickerAsync(string kind, string title, string? defaultDirectory, bool multiselect,
        IEnumerable<(string Extension, string Display)>? filter = null) {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsFreeBSD()) return null;
        // KDE 下优先用 kdialog：它是原生 KDE 对话框，外形与系统一致；
        // zenity 是 GTK 程序，在 KDE 上观感割裂，只作为最后兜底
        var isKde = (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "")
            .Contains("KDE", StringComparison.OrdinalIgnoreCase);
        var tools = isKde ? new[] { "kdialog", "zenity" } : new[] { "zenity", "kdialog" };
        foreach (var tool in tools) {
            if (!IsToolAvailable(tool)) continue;
            var args = new List<string>();
            switch (tool) {
                case "zenity":
                    args.Add(kind switch {
                        "folder" => "--file-selection",
                        "save" => "--file-selection",
                        _ => "--file-selection"
                    });
                    if (kind == "folder") args.Add("--directory");
                    if (kind == "save") args.Add("--save");
                    if (multiselect) args.Add("--multiple");
                    args.Add($"--title={title}");
                    if (filter is not null) {
                        var patterns = string.Join(" ", filter.Select(f => $"*.{f.Extension}"));
                        if (!string.IsNullOrWhiteSpace(patterns)) args.Add($"--file-filter={patterns}");
                    }
                    // 目录不存在时 zenity 会直接报错退出，此时不要传 --filename
                    if (!string.IsNullOrWhiteSpace(defaultDirectory) && Directory.Exists(defaultDirectory)) {
                        var name = kind == "save" ? defaultDirectory : defaultDirectory.TrimEnd('/');
                        args.Add($"--filename={name}{(kind == "save" ? "" : "/")}");
                    }
                    break;
                case "kdialog":
                    args.Add(kind switch {
                        "folder" => "--getexistingdirectory",
                        "save" => "--getsavefilename",
                        _ => "--getopenfilename"
                    });
                    args.Add(string.IsNullOrWhiteSpace(defaultDirectory) || !Directory.Exists(defaultDirectory) ? "." : defaultDirectory);
                    if (filter is not null) args.Add(string.Join(" ", filter.Select(f => $"*.{f.Extension}")));
                    args.Add("--title");
                    args.Add(title);
                    if (multiselect) args.Add("--multiple");
                    break;
            }
            try {
                var info = new ProcessStartInfo(tool) {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                foreach (var arg in args) info.ArgumentList.Add(arg);
                using var process = Process.Start(info);
                if (process is null) continue;
                var outputTask = process.StandardOutput.ReadToEndAsync();
                await process.WaitForExitAsync();
                var output = await outputTask;
                if (process.ExitCode == 1) {
                    Logger.Info($"{tool} 选择器被取消");
                    return [];
                }
                if (process.ExitCode != 0) {
                    var error = process.StandardError.ReadToEnd().Trim();
                    Logger.Warn($"{tool} 选择器失败（退出码 {process.ExitCode}）：{error}");
                    continue;
                }
                var results = output
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(l => l.Split('|')[0].Trim())
                    .Where(l => !string.IsNullOrWhiteSpace(l))
                    .ToList();
                Logger.Info($"{tool} 选择器返回：{string.Join(",", results)}");
                return results;
            }
            catch (Exception ex) {
                Logger.Warn(ex, $"调用 {tool} 失败，将尝试其它方式");
            }
        }
        return null;
    }


    /// <summary>取窗口的 X11 句柄（XWayland 下也可用），用于把 kdialog 挂成启动器的子窗口。</summary>
    private static string? TryGetX11WindowId(TopLevel owner) {
        try {
            var handle = owner.TryGetPlatformHandle();
            if (handle is null || handle.Handle == IntPtr.Zero) return null;
            var descriptor = handle.HandleDescriptor ?? string.Empty;
            if (!descriptor.Contains("XID", StringComparison.OrdinalIgnoreCase) &&
                !descriptor.Contains("x11", StringComparison.OrdinalIgnoreCase)) return null;
            return $"0x{handle.Handle.ToInt64():X}";
        } catch (Exception ex) {
            Logger.Warn(ex, "读取窗口 X11 句柄失败");
            return null;
        }
    }

    /// <summary>
    /// 用 kdialog 弹出原生 KDE 对话框，并通过 --attach 挂到启动器窗口上。
    /// 仅在拿到 X11 句柄时可用（纯 X11 会话或 XWayland 运行）：
    /// Wayland 原生会话下 KDE 的门户对话框无法建立真正的父子窗口关系，只能沿用门户。
    /// </summary>
    private static async Task<List<string>?> TryKdialogWithParentAsync(string kind, string title,
        string? defaultDirectory, bool multiselect, List<(string Extension, string Display)>? filter, string xid) {
        if (!OperatingSystem.IsLinux()) return null;
        if (!IsToolAvailable("kdialog")) return null;
        try {
            var info = new ProcessStartInfo("kdialog") {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            // 以 X11 客户端运行，才能让 --attach 生效
            info.Environment["QT_QPA_PLATFORM"] = "xcb";
            info.ArgumentList.Add("--attach");
            info.ArgumentList.Add(xid);
            info.ArgumentList.Add(kind switch {
                "folder" => "--getexistingdirectory",
                "save" => "--getsavefilename",
                _ => "--getopenfilename"
            });
            info.ArgumentList.Add(string.IsNullOrWhiteSpace(defaultDirectory) || !Directory.Exists(defaultDirectory)
                ? "."
                : defaultDirectory);
            if (filter is { Count: > 0 }) {
                info.ArgumentList.Add(string.Join(" ", filter.Select(f => $"*.{f.Extension}")));
            }
            info.ArgumentList.Add("--title");
            info.ArgumentList.Add(title);
            if (multiselect) info.ArgumentList.Add("--multiple");
            using var process = Process.Start(info);
            if (process is null) return null;
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var output = await outputTask;
            if (process.ExitCode == 1) {
                Logger.Info("kdialog 选择器被取消");
                return [];
            }
            if (process.ExitCode != 0) {
                var errorText = (await errorTask).Trim();
                Logger.Warn($"kdialog 选择器失败（退出码 {process.ExitCode}）：{errorText}");
                return null;
            }
            var results = output
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();
            Logger.Info($"kdialog 选择器返回：{string.Join(",", results)}");
            return results;
        } catch (Exception ex) {
            Logger.Warn(ex, "调用 kdialog 失败");
            return null;
        }
    }

    private static bool IsToolAvailable(string name) {
        try {
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            return path.Split(Path.PathSeparator)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Any(p => File.Exists(Path.Combine(p, name)));
        }
        catch {
            return false;
        }
    }


    /// <summary>弹窗期间盖住窗口的遮罩层，用于拦截点击并发出提示音（与 WPF 禁用窗口的观感一致）。</summary>
    private static int _overlayDepth;
    private static Control? _overlay;
    private static TopLevel? _overlayOwner;
    private static EventHandler<PointerPressedEventArgs>? _swallowPress;
    private static EventHandler<PointerReleasedEventArgs>? _swallowRelease;
    private static EventHandler<PointerWheelEventArgs>? _swallowWheel;

    private static IDisposable ShowModalOverlay(TopLevel? owner, int delayMs = 0) {
        var layer = OverlayLayer.GetOverlayLayer(owner);
        if (layer is null) return new NoopScope();
        if (delayMs > 0) {
            // 等选择器窗口真正出现后再遮挡，避免抢在弹窗之前把点击吞掉
            var scope = new DeferredOverlayScope();
            scope.Timer = new DispatcherTimer(TimeSpan.FromMilliseconds(delayMs), DispatcherPriority.Normal, (_, _) => {
                scope.Timer!.Stop();
                scope.Inner = ShowModalOverlay(owner);
            });
            scope.Timer.Start();
            return scope;
        }
        if (_overlayDepth++ == 0) {
            _overlayOwner = owner;
            _swallowPress = (_, e) => { Beep(); e.Handled = true; };
            _swallowRelease = (_, e) => { e.Handled = true; };
            _swallowWheel = (_, e) => { e.Handled = true; };
            owner.AddHandler(InputElement.PointerPressedEvent, _swallowPress, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            owner.AddHandler(InputElement.PointerReleasedEvent, _swallowRelease, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            owner.AddHandler(InputElement.PointerWheelChangedEvent, _swallowWheel, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            _overlay = new Border {
                Background = Avalonia.Media.Brushes.Transparent,
                IsHitTestVisible = true
            };
            _overlay.AddHandler(InputElement.PointerPressedEvent, (_, e) => {
                e.Handled = true;
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            _overlay.AddHandler(InputElement.PointerReleasedEvent, (_, e) => {
                e.Handled = true;
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            layer.Children.Add(_overlay);
        }
        return new OverlayScope(layer);
    }

    private sealed class OverlayScope(OverlayLayer root) : IDisposable {
        public void Dispose() {
            if (--_overlayDepth > 0) return;
            _overlayDepth = 0;
            if (_overlay is not null) {
                root.Children.Remove(_overlay);
                _overlay = null;
            }
            if (_overlayOwner is not null) {
                if (_swallowPress is not null) _overlayOwner.RemoveHandler(InputElement.PointerPressedEvent, _swallowPress);
                if (_swallowRelease is not null) _overlayOwner.RemoveHandler(InputElement.PointerReleasedEvent, _swallowRelease);
                if (_swallowWheel is not null) _overlayOwner.RemoveHandler(InputElement.PointerWheelChangedEvent, _swallowWheel);
                _overlayOwner = null;
                _swallowPress = null;
                _swallowRelease = null;
                _swallowWheel = null;
            }
        }
    }

    private sealed class DeferredOverlayScope : IDisposable {
        public DispatcherTimer? Timer;
        public IDisposable? Inner;
        public void Dispose() {
            Timer?.Stop();
            Inner?.Dispose();
        }
    }

    private sealed class NoopScope : IDisposable {
        public void Dispose() { }
    }

    /// <summary>发出系统提示音（点击不可用区域时）。</summary>
    private static void Beep() {
        try {
            if (OperatingSystem.IsWindows()) {
                NativeBeep(0);
                return;
            }
            if (OperatingSystem.IsMacOS()) {
                RunQuietly("afplay", "/System/Library/Sounds/Ping.aiff");
                return;
            }
            // Linux / BSD：优先用 freedesktop 声音主题，避免往终端写 \a（会变成 konsole 的响铃）
            RunQuietly("canberra-gtk-play", "-i", "dialog-warning");
            if (!File.Exists("/usr/bin/canberra-gtk-play")) {
                RunQuietly("paplay", "/usr/share/sounds/freedesktop/stereo/dialog-warning.oga");
            }
        }
        catch {
        }
    }

    private static void RunQuietly(string file, params string[] args) {
        try {
            var info = new ProcessStartInfo(file) {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var arg in args) info.ArgumentList.Add(arg);
            using var process = Process.Start(info);
            // 不等待退出：提示音是异步的，阻塞会拖慢遮罩消失
            process?.Dispose();
        }
        catch {
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool NativeBeep(uint frequency);

    /// <summary>把 "~" 展开为用户主目录，并去掉多余的引号。</summary>
    private static string NormalizeLocalPath(string path) {
        var value = path.Trim().Trim('"');
        if (value == "~" || value.StartsWith("~/")) {
            value = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), value.Length > 2 ? value[2..] : "");
        }
        return value;
    }

    #region 内部实现

    private static async Task<IStorageFile?> SaveFileAsync(TopLevel owner, string title, string defaultFileName, string? defaultDirectory, List<(string Extension, string Display)>? filter) {
        var options = new FilePickerSaveOptions {
            Title = title,
            SuggestedFileName = string.IsNullOrWhiteSpace(defaultFileName) ? null : defaultFileName,
            DefaultExtension = filter is { Count: > 0 } ? filter[0].Extension : null,
            ShowOverwritePrompt = true,
            FileTypeChoices = filter is { Count: > 0 }
                ? filter.Select(f => new FilePickerFileType(f.Display) { Patterns = [$"*.{f.Extension}"] }).ToList()
                : null,
            SuggestedStartLocation = await GetStartFolderAsync(owner, defaultDirectory)
        };
        var filterText = filter is null
            ? ""
            : string.Join("|", filter.Select(f => f.Display + "(*." + f.Extension + ")|*." + f.Extension));
        Logger.Info($"保存弹窗：{title}（FileName={options.SuggestedFileName}, Filter={filterText}）");
        return await owner.StorageProvider.SaveFilePickerAsync(options);
    }

    private static async Task<IReadOnlyList<IStorageFile>> OpenFilesAsync(TopLevel owner, string title, bool multiselect, string? defaultDirectory, List<FilePickerFileType>? types) {
        var options = new FilePickerOpenOptions {
            Title = title,
            AllowMultiple = multiselect,
            FileTypeFilter = types is { Count: > 0 } ? types : null,
            SuggestedStartLocation = await GetStartFolderAsync(owner, defaultDirectory)
        };
        var filterText = types is null
            ? ""
            : string.Join("|", types.Select(t => t.Name + "(" + string.Join(";", t.Patterns ?? []) + ")"));
        Logger.Info($"选择文件弹窗：{title}（Multiselect={multiselect}, Filter={filterText}）");
        return await owner.StorageProvider.OpenFilePickerAsync(options) ?? [];
    }

    private static async Task<IReadOnlyList<IStorageFolder>> OpenFoldersAsync(TopLevel owner, string title, bool multiselect, string? defaultDirectory) {
        var options = new FolderPickerOpenOptions {
            Title = title,
            AllowMultiple = multiselect,
            SuggestedStartLocation = await GetStartFolderAsync(owner, defaultDirectory)
        };
        Logger.Info($"选择文件夹弹窗：{title}（Multiselect={multiselect}）");
        return await owner.StorageProvider.OpenFolderPickerAsync(options) ?? [];
    }

    private static async Task<IStorageFolder?> GetStartFolderAsync(TopLevel owner, string? defaultDirectory) {
        if (string.IsNullOrEmpty(defaultDirectory) || !DirectoryUtils.Exists(defaultDirectory)) return null;
        try {
            return await owner.StorageProvider.TryGetFolderFromPathAsync(PathUtils.ToShortPath(defaultDirectory));
        } catch (Exception ex) {
            Logger.Warn(ex, $"设置弹窗初始目录失败：{defaultDirectory}");
            return null;
        }
    }

    /// <summary>
    /// 读取「某个弹窗上次使用的目录」。由宿主（PCL）接到设置系统上，
    /// 用来模拟 WPF 文件对话框自动记住上次位置的体验。
    /// </summary>
    public static Func<string, string?>? GetRememberedDirectory { get; set; }

    /// <summary>记录「某个弹窗这次使用的目录」，与 <see cref="GetRememberedDirectory"/> 配对。</summary>
    public static Action<string, string>? SetRememberedDirectory { get; set; }

    /// <summary>
    /// 校正起始目录：调用方经常把「上次使用的文件路径」当成目录传进来（例如 export_config.txt），
    /// 直接交给门户会得到一个无效的 current_folder，导致弹窗每次都开在奇怪的位置。
    /// 这里把文件路径换成它的父目录，目录不存在时退回 <c>null</c>（交给系统沿用上次位置）。
    /// </summary>
    /// <summary>把一次成功选择的结果所在目录记下来，供下次打开同一弹窗时使用。</summary>
    private static void RememberDirectory(string title, string? selectedPath) {
        if (SetRememberedDirectory is null || string.IsNullOrEmpty(selectedPath)) return;
        try {
            var path = PathUtils.ForApi(selectedPath);
            var dir = File.Exists(path) ? Path.GetDirectoryName(path) : path;
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) SetRememberedDirectory(title, dir);
        } catch (Exception ex) {
            Logger.Warn(ex, "记录文件弹窗目录失败");
        }
    }

    internal static string? NormalizeStartDirectory(string? directory) {
        if (string.IsNullOrWhiteSpace(directory)) return null;
        try {
            var path = PathUtils.ForApi(directory.Trim());
            if (File.Exists(path)) path = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(path)) return null;
            if (!Directory.Exists(path)) return null;
            return path;
        } catch (Exception ex) {
            Logger.Warn(ex, $"校正起始目录失败：{directory}");
            return null;
        }
    }

    /// <summary>
    /// 把过滤器转换成「单个扩展名 + 显示名」的列表，供 kdialog / zenity 使用。
    /// 一个显示名对应多个扩展名时拆成多条，保证原生选择器也能按类型过滤。
    /// </summary>
    internal static List<(string Extension, string Display)>? ToExtensionList(
        OneOf<IEnumerable<(string[] Extensions, string Display)>, string>? filter) {
        if (filter is not { } value) return null;
        var result = new List<(string Extension, string Display)>();
        if (value.Is<string>()) {
            var parts = value.As<string>().Split('|');
            for (var i = 0; i + 1 < parts.Length; i += 2) {
                foreach (var pattern in parts[i + 1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
                    var ext = pattern.TrimStart('*').TrimStart('.');
                    if (!string.IsNullOrWhiteSpace(ext)) result.Add((ext, parts[i]));
                }
            }
        } else {
            foreach (var f in value.As<IEnumerable<(string[] Extensions, string Display)>>()) {
                foreach (var ext in f.Extensions) {
                    if (!string.IsNullOrWhiteSpace(ext)) result.Add((ext, f.Display));
                }
            }
        }
        return result.Count == 0 ? null : result;
    }

    private static List<FilePickerFileType>? BuildFileTypes(OneOf<IEnumerable<(string[] Extensions, string Display)>, string>? filter) {
        if (filter is not { } value) return null;
        if (value.Is<string>()) return ParseFilterString(value.As<string>());
        return value.As<IEnumerable<(string[] Extensions, string Display)>>()
            .Select(f => new FilePickerFileType(f.Display) {
                Patterns = f.Extensions.Select(e => $"*.{e}").ToList()
            })
            .ToList();
    }

    /// <summary>
    /// 解析 Win32 风格的过滤器字符串，如 <c>"java.exe|java.exe"</c> 或 <c>"图片|*.png;*.jpg"</c>。
    /// </summary>
    private static List<FilePickerFileType>? ParseFilterString(string filter) {
        var parts = filter.Split('|');
        if (parts.Length < 2) return null;

        var types = new List<FilePickerFileType>();
        for (var i = 0; i + 1 < parts.Length; i += 2) {
            var patterns = parts[i + 1]
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => p.Contains('*') || p.Contains('?') ? p : $"*{p}")
                .ToList();
            if (patterns.Count == 0) continue;
            types.Add(new FilePickerFileType(parts[i]) { Patterns = patterns });
        }
        return types.Count == 0 ? null : types;
    }

    #endregion

}
