// SPDX-License-Identifier: Apache-2.0
using Xunit;
namespace PCL.Tests;

public class InternalCommandTests {
    /// <summary>
    /// 内存清理按钮：非 Windows 上不应崩溃，只提示不可用。
    /// </summary>
    [Fact]
    public void Memory_optimize_is_safe_on_non_windows() {
        var ex = Record.Exception(() => global::PCL.PageOtherTest.MemoryOptimizeInternal(false));
        Assert.Null(ex);
        if (!OperatingSystem.IsWindows()) {
            ex = Record.Exception(() => global::PCL.PageOtherTest.MemoryOptimize(false));
            Assert.Null(ex);
        }
    }

    /// <summary>
    /// 可用物理内存读取必须有兜底，不能抛异常。
    /// </summary>
    [Fact]
    public void Available_memory_never_throws() {
        var value = global::PCL.ModBase.GetAvailablePhysicalMemory();
        Assert.True(value >= 0);
    }
}
