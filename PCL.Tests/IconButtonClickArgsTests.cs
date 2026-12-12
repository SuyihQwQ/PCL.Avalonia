// SPDX-License-Identifier: Apache-2.0
using Avalonia.Input; using Xunit;
namespace PCL.Tests;

/// <summary>
/// MyIconButton.Click 必须携带 PointerReleasedEventArgs。
/// 之前是 EventArgs 且 RaiseEvent 传 EventArgs.Empty，导致 Mod 管理页删除按钮读 KeyModifiers 时强转失败、
/// 点了完全没反应（Option Strict Off 让这种签名不匹配在编译期被放过）。
/// </summary>
public class IconButtonClickArgsTests {
    [Fact]
    public void Click_event_carries_pointer_released_args() {
        var evt = typeof(global::PCL.MyIconButton).GetEvent("Click");
        Assert.NotNull(evt);
        var invoke = evt!.EventHandlerType!.GetMethod("Invoke")!;
        var parameters = invoke.GetParameters();
        Assert.Equal(2, parameters.Length);
        Assert.Equal(typeof(PointerReleasedEventArgs), parameters[1].ParameterType);
    }

    [Fact]
    public void Delete_handler_signature_matches_the_event() {
        // 处理函数的第二个参数必须能从事件参数直接赋值，否则运行期会 InvalidCastException
        var handler = typeof(global::PCL.PageInstanceMod).GetMethod("Delete_Click")!;
        var eventParam = typeof(global::PCL.MyIconButton).GetEvent("Click")!.EventHandlerType!
            .GetMethod("Invoke")!.GetParameters()[1].ParameterType;
        Assert.True(eventParam.IsAssignableFrom(handler.GetParameters()[1].ParameterType),
            $"Delete_Click 的参数 {handler.GetParameters()[1].ParameterType.Name} 无法接收 {eventParam.Name}");
    }
}
