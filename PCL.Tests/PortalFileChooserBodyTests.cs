// SPDX-License-Identifier: Apache-2.0
// MessageWriter 是 ref struct，按值传给辅助方法会丢掉写入偏移，产生非法 D-Bus 报文。
// 这里用非法 handle_token 让门户返回错误响应（不会弹窗），验证选项确实被正确序列化。
using Avalonia.Platform.Storage;
using Tmds.DBus.Protocol;
using Xunit;
namespace PCL.Tests;

public class PortalFileChooserBodyTests {
    private static async Task<string> TryAsync(Kit kit) {
        using var connection = new DBusConnection(DBusAddress.Session!);
        await connection.ConnectAsync();
        var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: "org.freedesktop.portal.Desktop",
            path: "/org/freedesktop/portal/desktop",
            @interface: "org.freedesktop.portal.FileChooser",
            member: "OpenFile", signature: "ssa{sv}");
        writer.WriteString("");
        writer.WriteString("t");
        var types = kit == Kit.Filters ? new List<FilePickerFileType> { new("图片") { Patterns = ["*.png"] } } : null;
        MeloongCore.Compat.PortalFileChooser.WriteOptions(ref writer, "bad token!",
            multiple: false, directory: kit == Kit.Folder, defaultDirectory: kit == Kit.Folder ? "/tmp" : null,
            defaultFileName: null, version: 4, types: types);
        var task = connection.CallMethodAsync(writer.CreateMessage(),
            static (m, _) => m.GetBodyReader().ReadObjectPathAsString());
        writer.Dispose();
        try { await task; return "accepted"; }
        catch (DBusConnectionClosedException) { return "INVALID BODY"; }
        catch (Exception ex) { return ex.GetType().Name; }
    }

    private enum Kit { Token, Folder, Filters }

    [Fact]
    public async Task Options_are_serialized_into_a_valid_message_body() {
        if (string.IsNullOrWhiteSpace(DBusAddress.Session)) return;
        var results = new List<string>();
        foreach (var kit in new[] { Kit.Token, Kit.Folder, Kit.Filters }) results.Add($"{kit}={await TryAsync(kit)}");
        File.AppendAllText("/tmp/body.log", string.Join("\n", results) + "\n");
        foreach (var line in results) Assert.DoesNotContain("INVALID BODY", line);
    }
}
