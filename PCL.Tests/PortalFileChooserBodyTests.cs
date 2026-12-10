// SPDX-License-Identifier: Apache-2.0
// 校验写入 xdg-desktop-portal 的消息确实合法：
// 用非法的 handle_token 让门户返回错误响应（不会弹窗），若报文非法 dbus-broker 会直接断开连接。
using Avalonia.Platform.Storage;
using Tmds.DBus.Protocol;
using Xunit;
namespace PCL.Tests;

public class PortalFileChooserBodyTests {
    private static async Task<string> CallAsync(string label, string? folder) {
        using var connection = new DBusConnection(DBusAddress.Session!);
        await connection.ConnectAsync();
        var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: "org.freedesktop.portal.Desktop",
            path: "/org/freedesktop/portal/desktop",
            @interface: "org.freedesktop.portal.FileChooser",
            member: "OpenFile", signature: "ssa{sv}");
        writer.WriteString("");
        writer.WriteString("t");
        MeloongCore.Compat.PortalFileChooser.WriteOptions(ref writer, "bad token!",
            multiple: false, directory: folder is not null, defaultDirectory: folder,
            defaultFileName: null, version: 4, types: null);
        var task = connection.CallMethodAsync(writer.CreateMessage(),
            static (m, _) => m.GetBodyReader().ReadObjectPathAsString());
        writer.Dispose();
        try {
            await task;
            return $"{label}=accepted";
        } catch (DBusConnectionClosedException) {
            return $"{label}=INVALID BODY";
        } catch (Exception ex) {
            return $"{label}={ex.GetType().Name}";
        }
    }

    [Fact]
    public async Task Options_are_serialized_into_a_valid_message_body() {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsFreeBSD()) return;
        if (string.IsNullOrWhiteSpace(DBusAddress.Session)) return;
        var results = new[] { await CallAsync("simple", null), await CallAsync("folder", "/tmp") };
        File.AppendAllText("/tmp/portal-body.log", string.Join("\n", results) + "\n");
        foreach (var line in results) Assert.DoesNotContain("INVALID BODY", line);
    }
}
