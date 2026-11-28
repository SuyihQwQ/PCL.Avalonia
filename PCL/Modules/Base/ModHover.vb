Imports Avalonia
Imports Avalonia.Controls
Imports Avalonia.VisualTree

''' <summary>
''' 支持在滚动后按真实指针位置强制刷新悬停状态的控件。
''' macOS 等平台滚动滚轮时不会重新计算指针悬停，导致高亮停留在滚动前的位置。
''' </summary>
Public Interface IHoverRefresh
    ''' <summary>
    ''' 按给定的悬停状态刷新外观；之后收到真实的指针事件时恢复为自动判断。
    ''' </summary>
    Sub RefreshHoverState(Hovered As Boolean)
End Interface

Public Module ModHover

    ''' <summary>
    ''' 滚动后按指针位置重新计算一次悬停状态。
    ''' </summary>
    Public Sub RefreshAfterScroll(Root As InputElement, PositionInRoot As Point)
        If Root Is Nothing Then Return
        Try
            Dim Hit As Visual = Nothing
            Try
                Hit = TryCast(Root.InputHitTest(PositionInRoot), Visual)
            Catch ex As Exception
                Logger.Warn(ex, "滚动后命中测试失败")
            End Try
            For Each Control In Root.GetVisualDescendants().OfType(Of Control)()
                Dim Target = TryCast(Control, IHoverRefresh)
                If Target Is Nothing Then Continue For
                Target.RefreshHoverState(IsInside(Hit, Control))
            Next
        Catch ex As Exception
            Logger.Warn(ex, "滚动后刷新悬停状态失败")
        End Try
    End Sub

    ''' <summary>
    ''' <paramref name="Hit"/> 是否位于 <paramref name="Container"/> 之内（含自身）。
    ''' </summary>
    Private Function IsInside(Hit As Visual, Container As Visual) As Boolean
        If Hit Is Nothing Then Return False
        Dim Current As Visual = Hit
        Do While Current IsNot Nothing
            If Current Is Container Then Return True
            Current = TryCast(Current.GetVisualParent(), Visual)
        Loop
        Return False
    End Function

End Module
