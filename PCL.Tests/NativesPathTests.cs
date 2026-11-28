// SPDX-License-Identifier: Apache-2.0
using Xunit;
namespace PCL.Tests;

public class NativesPathTests {
    /// <summary>
    /// Natives 解压目标必须保留结尾分隔符，否则解压出的本地库会被写到文件夹外面
    /// （PathUtils.ForApi 在 Windows 上会去掉结尾分隔符并加 \\?\ 前缀）。
    /// </summary>
    [Fact]
    public void Natives_folder_keeps_trailing_separator() {
        var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PCL-Natives-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(root);
        try {
            var instance = new global::PCL.ModMinecraft.McInstance(root + System.IO.Path.DirectorySeparatorChar + "1.20");
            var folder = global::PCL.ModLaunch.GetNativesFolder(instance);
            Assert.False(string.IsNullOrWhiteSpace(folder));
            Assert.True(folder.EndsWith("\\") || folder.EndsWith("/"), $"Natives 文件夹缺少结尾分隔符：{folder}");
            // ForApi 在 Windows 上会去掉结尾分隔符，说明不能直接把它当作拼接前缀
            Assert.Contains("1.20-natives", folder);
        } finally {
            System.IO.Directory.Delete(root, true);
        }
    }
}
