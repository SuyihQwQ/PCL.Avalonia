// SPDX-License-Identifier: Apache-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Tmds.DBus.Protocol;

namespace MeloongCore.Compat;

/// <summary>
/// 直接调用 xdg-desktop-portal 的文件选择器。
/// <para>
/// 与 <see cref="Avalonia.Platform.Storage.IStorageProvider"/> 的做法相比，这里显式传了
/// <c>modal</c> 选项，并且保证 <c>parent_window</c> 一定带上启动器窗口的句柄，
/// 这样对话框才是启动器窗口的模态子窗口：不会单独出现在任务栏里，
/// 父窗口变暗交给窗口管理器（KDE 自带的行为）处理。
/// </para>
/// </summary>
public static class PortalFileChooser {

    private const string Service = "org.freedesktop.portal.Desktop";
    private const string ObjectPath = "/org/freedesktop/portal/desktop";
    private const string FileChooserInterface = "org.freedesktop.portal.FileChooser";
    private const string RequestInterface = "org.freedesktop.portal.Request";

    private static readonly SemaphoreSlim ConnectionInitLock = new(1, 1);
    private static DBusConnection? _connection;
    private static bool _connectionFailed;
    private static uint _version;
    private static bool _versionKnown;

    /// <summary>门户是否可用（xdg-desktop-portal 的 FileChooser 至少为版本 1）。</summary>
    public static async Task<bool> IsAvailableAsync() {
        var connection = await GetConnectionAsync().ConfigureAwait(false);
        if (connection is null) return false;
        if (_versionKnown) return _version >= 1;
        try {
            var version = await GetVersionAsync(connection).ConfigureAwait(false);
            _version = version;
            _versionKnown = true;
            Logger.Info($"xdg-desktop-portal FileChooser 版本：{version}");
            return version >= 1;
        } catch (Exception ex) {
            Logger.Warn(ex, "读取 xdg-desktop-portal 版本失败");
            _version = 0;
            _versionKnown = true;
            return false;
        }
    }

    /// <summary>选择文件；返回空数组表示用户取消，返回 <c>null</c> 表示门户不可用。</summary>
    public static Task<string[]?> OpenFileAsync(TopLevel owner, string title, string? defaultDirectory,
        bool multiple, IReadOnlyList<FilePickerFileType>? types)
        => ShowAsync(owner, "OpenFile", title, defaultDirectory, null, multiple, false, types);

    /// <summary>选择文件夹；返回空数组表示用户取消，返回 <c>null</c> 表示门户不可用。</summary>
    public static Task<string[]?> OpenFolderAsync(TopLevel owner, string title, string? defaultDirectory, bool multiple)
        => ShowAsync(owner, "OpenFile", title, defaultDirectory, null, multiple, true, null);

    /// <summary>保存文件；返回单元素数组表示选择结果，空数组表示取消，<c>null</c> 表示门户不可用。</summary>
    public static Task<string[]?> SaveFileAsync(TopLevel owner, string title, string? defaultDirectory,
        string? defaultFileName, IReadOnlyList<FilePickerFileType>? types)
        => ShowAsync(owner, "SaveFile", title, defaultDirectory, defaultFileName, false, false, types);

    private static async Task<string[]?> ShowAsync(TopLevel owner, string method, string title,
        string? defaultDirectory, string? defaultFileName, bool multiple, bool directory,
        IReadOnlyList<FilePickerFileType>? types) {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsFreeBSD()) return null;
        try {
            return await ShowCoreAsync(owner, method, title, defaultDirectory, defaultFileName, multiple, directory, types)
                .ConfigureAwait(false);
        } catch (DBusConnectionClosedException) {
            // 上一次调用可能让连接失效，重建后重试一次
            Logger.Warn("D-Bus 连接已失效，重新连接后重试文件选择");
            DropConnection();
            _versionKnown = false;
            return await ShowCoreAsync(owner, method, title, defaultDirectory, defaultFileName, multiple, directory, types)
                .ConfigureAwait(false);
        }
    }

    private static async Task<string[]?> ShowCoreAsync(TopLevel owner, string method, string title,
        string? defaultDirectory, string? defaultFileName, bool multiple, bool directory,
        IReadOnlyList<FilePickerFileType>? types) {
        var connection = await GetConnectionAsync().ConfigureAwait(false);
        if (connection is null) return null;
        if (!await IsAvailableAsync().ConfigureAwait(false)) return null;

        // xdg-foreign 导出必须发生在 UI 线程；此方法可能已被降到线程池上，这里切回 UI 线程
        ParentHandle parent;
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) {
            parent = await AcquireParentHandleAsync(owner).ConfigureAwait(true);
        } else {
            parent = await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(
                () => AcquireParentHandleAsync(owner)).ConfigureAwait(false);
        }
        var token = "pcl" + Guid.NewGuid().ToString("N")[..12];
        var requestPath = BuildRequestPath(connection, token);

        var completion = new TaskCompletionSource<(uint Response, Dictionary<string, VariantValue> Results)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var subscription = await connection.WatchSignalAsync(null, requestPath, RequestInterface, "Response",
            ReadResponse, notification => {
                try {
                    if (notification.IsCompletion) {
                        if (notification.Exception is { } exception) completion.TrySetException(exception);
                    } else {
                        completion.TrySetResult(notification.Value);
                    }
                } catch (Exception ex) {
                    completion.TrySetException(ex);
                }
            }, ObserverFlags.None, emitOnCapturedContext: false).ConfigureAwait(false);

        try {
            var writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(destination: Service, path: ObjectPath,
                @interface: FileChooserInterface, member: method, signature: "ssa{sv}");
            writer.WriteString(parent.Handle);
            writer.WriteString(title ?? string.Empty);
            WriteOptions(ref writer, token, multiple, directory, defaultDirectory, defaultFileName, _version, types);
            // 注意：必须在 writer 释放前先把调用排队，否则消息缓冲区可能已被回收
            var callTask = connection.CallMethodAsync(writer.CreateMessage(),
                static (message, _) => message.GetBodyReader().ReadObjectPathAsString());
            writer.Dispose();
            {
                var actualPath = await callTask.ConfigureAwait(false);
                if (!string.IsNullOrEmpty(actualPath) && actualPath != requestPath) {
                    // 门户可以返回与预判不同的请求路径；按返回的路径再挂一次监听
                    var extra = await connection.WatchSignalAsync(null, actualPath, RequestInterface, "Response",
                        ReadResponse, notification => {
                            try {
                                if (notification.IsCompletion) {
                                    if (notification.Exception is { } exception) completion.TrySetException(exception);
                                } else {
                                    completion.TrySetResult(notification.Value);
                                }
                            } catch (Exception ex) {
                                completion.TrySetException(ex);
                            }
                        }, ObserverFlags.None, emitOnCapturedContext: false).ConfigureAwait(false);
                    subscription.Dispose();
                    subscription = extra;
                }
            }

            var finished = await Task.WhenAny(completion.Task, Task.Delay(TimeSpan.FromMinutes(5))).ConfigureAwait(false);
            if (finished != completion.Task) {
                Logger.Warn("等待文件选择器响应超时");
                return null;
            }
            var (response, results) = await completion.Task.ConfigureAwait(false);
            if (response != 0) {
                Logger.Info("文件选择器被取消");
                return [];
            }
            if (results.TryGetValue("uris", out var urisVariant)) {
                return urisVariant.GetArray<string>()
                    .Select(uri => new Uri(uri).LocalPath)
                    .Where(path => !string.IsNullOrEmpty(path))
                    .ToArray();
            }
            if (results.TryGetValue("current_folder", out var folderVariant)) {
                // 文件夹选择器返回 current_folder 或 uris，个别后端只给前者
                var bytes = folderVariant.GetArray<byte>();
                var folder = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
                if (!string.IsNullOrEmpty(folder)) return [folder];
            }
            return [];
        } catch (Exception ex) {
            Logger.Warn(ex, "调用 xdg-desktop-portal 文件选择器失败");
            // 连接被对端关闭（例如上次调用异常）时丢弃它，下次重新建立
            if (ex is DBusConnectionClosedException || ex.Message.Contains("Connection closed", StringComparison.OrdinalIgnoreCase)) {
                DropConnection();
            }
            return null;
        } finally {
            subscription.Dispose();
            parent.Dispose();
        }
    }

    private static (uint, Dictionary<string, VariantValue>) ReadResponse(Message message, object? state) {
        var reader = message.GetBodyReader();
        var response = reader.ReadUInt32();
        var results = reader.ReadDictionaryOfStringToVariantValue();
        return (response, results);
    }

    internal static void WriteOptions(ref MessageWriter writer, string token, bool multiple, bool directory,
        string? defaultDirectory, string? defaultFileName, uint version,
        IReadOnlyList<FilePickerFileType>? types) {
        var start = writer.WriteDictionaryStart();
        WriteBoolOption(ref writer, "modal", true);
        WriteBoolOption(ref writer, "multiple", multiple);
        WriteBoolOption(ref writer, "directory", directory);
        WriteStringOption(ref writer, "handle_token", token);

        if (!string.IsNullOrWhiteSpace(defaultFileName)) WriteStringOption(ref writer, "current_name", defaultFileName);
        if (!string.IsNullOrWhiteSpace(defaultDirectory) && Directory.Exists(defaultDirectory)) {
            WriteCurrentFolderOption(ref writer, defaultDirectory!);
        }
        if (types is { Count: > 0 } && TryBuildFilters(types, out var filters)) {
            writer.WriteDictionaryEntryStart();
            writer.WriteString("filters");
            writer.WriteSignature("a(sa(us))");
            var filtersStart = writer.WriteArrayStart(DBusType.Struct);
            foreach (var filter in filters) {
                writer.WriteStructureStart();
                writer.WriteString(filter.Name);
                var rulesStart = writer.WriteArrayStart(DBusType.Struct);
                foreach (var (kind, value) in filter.Rules) {
                    writer.WriteStructureStart();
                    writer.WriteUInt32(kind);
                    writer.WriteString(value);
                }
                writer.WriteArrayEnd(rulesStart);
            }
            writer.WriteArrayEnd(filtersStart);
        }
        writer.WriteDictionaryEnd(start);
    }

    private static void WriteBoolOption(ref MessageWriter writer, string key, bool value) {
        writer.WriteDictionaryEntryStart();
        writer.WriteString(key);
        writer.WriteVariantBool(value);
    }

    private static void WriteStringOption(ref MessageWriter writer, string key, string value) {
        writer.WriteDictionaryEntryStart();
        writer.WriteString(key);
        writer.WriteVariantString(value);
    }

    private static void WriteCurrentFolderOption(ref MessageWriter writer, string directory) {
        writer.WriteDictionaryEntryStart();
        writer.WriteString("current_folder");
        writer.WriteSignature("ay");
        var bytes = Encoding.UTF8.GetBytes(directory + "\0");
        var start = writer.WriteArrayStart(DBusType.Byte);
        writer.WriteArray(bytes);
        writer.WriteArrayEnd(start);
    }

    internal static bool TryBuildFilters(IReadOnlyList<FilePickerFileType> types,
        out List<(string Name, List<(uint Kind, string Value)> Rules)> filters) {
        filters = [];
        foreach (var type in types) {
            var rules = new List<(uint, string)>();
            foreach (var pattern in type.Patterns ?? []) {
                if (!string.IsNullOrWhiteSpace(pattern)) rules.Add((0, pattern));
            }
            foreach (var mime in type.MimeTypes ?? []) {
                if (!string.IsNullOrWhiteSpace(mime)) rules.Add((1, mime));
            }
            if (rules.Count > 0) filters.Add((type.Name ?? "Files", rules));
        }
        return filters.Count > 0;
    }

    /// <summary>仅供测试：按门户约定拼出请求对象路径。</summary>
    internal static string BuildRequestPathForTests(string uniqueName, string token) {
        var sender = uniqueName.TrimStart(':').Replace('.', '_');
        return $"/org/freedesktop/portal/desktop/request/{sender}/{token}";
    }

    internal static string BuildRequestPath(DBusConnection connection, string token) {
        var unique = connection.UniqueName ?? ":1.0";
        var sender = unique.TrimStart(':').Replace('.', '_');
        return $"/org/freedesktop/portal/desktop/request/{sender}/{token}";
    }

    private static void DropConnection() {
        try {
            _connection?.Dispose();
        } catch {
            // 连接已经断开时释放会抛异常，忽略
        }
        _connection = null;
        _connectionFailed = false;
    }

    private static async Task<DBusConnection?> GetConnectionAsync() {
        if (_connection is not null) return _connection;
        if (_connectionFailed) return null;
        await ConnectionInitLock.WaitAsync().ConfigureAwait(false);
        try {
            if (_connection is not null) return _connection;
            if (_connectionFailed) return null;
            try {
                var address = DBusAddress.Session;
                if (string.IsNullOrWhiteSpace(address)) {
                    _connectionFailed = true;
                    Logger.Warn("没有可用的会话 D-Bus，文件选择门户不可用");
                    return null;
                }
                var connection = new DBusConnection(address);
                await connection.ConnectAsync().ConfigureAwait(false);
                _connection = connection;
                Logger.Info("已连接会话 D-Bus，文件选择将使用 xdg-desktop-portal");
                return connection;
            } catch (Exception ex) {
                _connectionFailed = true;
                Logger.Warn(ex, "连接会话 D-Bus 失败");
                return null;
            }
        } finally {
            ConnectionInitLock.Release();
        }
    }

    private static Task<uint> GetVersionAsync(DBusConnection connection) {
        var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: Service, path: ObjectPath,
            @interface: "org.freedesktop.DBus.Properties", member: "Get",
            signature: "ss");
        writer.WriteString(FileChooserInterface);
        writer.WriteString("version");
        var callTask = connection.CallMethodAsync(writer.CreateMessage(), static (message, _) => {
            var reader = message.GetBodyReader();
            var value = reader.ReadVariantValue();
            return value.GetUInt32();
        });
        writer.Dispose();
        return callTask;
    }

    /// <summary>
    /// 取得门户需要的 parent_window 句柄。
    /// X11/XWayland 直接使用窗口 XID；Wayland 下反射调用 Avalonia 后端的 xdg-foreign 导出。
    /// </summary>
    private static async Task<ParentHandle> AcquireParentHandleAsync(TopLevel? owner) {
        if (owner is null) return new ParentHandle(string.Empty, null);
        try {
            var platformHandle = owner.TryGetPlatformHandle();
            if (platformHandle is not null && platformHandle.Handle != IntPtr.Zero) {
                var descriptor = platformHandle.HandleDescriptor ?? string.Empty;
                var isX11 = descriptor.Contains("XID", StringComparison.OrdinalIgnoreCase) ||
                            descriptor.Contains("x11", StringComparison.OrdinalIgnoreCase);
                if (isX11) {
                    var x11Handle = $"x11:0x{platformHandle.Handle.ToInt64():X}";
                    Logger.Info($"X11 门户父窗口句柄：{x11Handle}");
                    return new ParentHandle(x11Handle, null);
                }
            }
        } catch (Exception ex) {
            Logger.Warn(ex, "读取窗口平台句柄失败");
        }
        try {
            // Avalonia.Wayland.WindowImpl 的 xdg-foreign 导出在 UI 线程上完成，
            // 必须 await 而不能同步等待，否则会把 UI 线程自己锁死、拿不到句柄。
            var impl = owner.PlatformImpl;
            var method = impl?.GetType().GetMethod("AcquirePortalParentLeaseAsync",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (method is null) return new ParentHandle(string.Empty, null);
            if (method.Invoke(impl, null) is not Task task) return new ParentHandle(string.Empty, null);
            var completed = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(3))).ConfigureAwait(true);
            if (completed != task) {
                Logger.Warn("获取 Wayland 门户父窗口句柄超时");
                return new ParentHandle(string.Empty, null);
            }
            var lease = task.GetType().GetProperty("Result")?.GetValue(task);
            if (lease is null) return new ParentHandle(string.Empty, null);
            var handle = lease.GetType().GetProperty("Handle")?.GetValue(lease) as string;
            Logger.Info($"Wayland 门户父窗口句柄：{handle}");
            return new ParentHandle(handle ?? string.Empty, lease);
        } catch (Exception ex) {
            Logger.Warn(ex, "获取 Wayland 门户父窗口句柄失败");
            return new ParentHandle(string.Empty, null);
        }
    }

    private readonly struct ParentHandle(string handle, object? lease) : IDisposable {
        public string Handle { get; } = handle;

        public void Dispose() {
            if (lease is IAsyncDisposable asyncDisposable) {
                try {
                    _ = asyncDisposable.DisposeAsync().AsTask().ContinueWith(
                        static t => _ = t.Exception, TaskScheduler.Default);
                } catch {
                    // 释放失败不影响选择结果
                }
            } else if (lease is IDisposable disposable) {
                try {
                    disposable.Dispose();
                } catch {
                    // 同上
                }
            }
        }
    }
}
