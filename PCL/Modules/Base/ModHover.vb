Imports Avalonia
Imports Avalonia.Controls
Imports Avalonia.Input
Imports Avalonia.VisualTree

''' <summary>
''' 支持在滚动后按真实指针位置强制刷新悬停状态的控件。
''' 滚动滚轮时指针没有移动，系统不会重新计算悬停，导致高亮停留在滚动前的位置。
''' </summary>
Public Interface IHoverRefresh
    ''' <summary>
    ''' 按给定的悬停状态刷新外观；之后收到真实的指针事件时恢复为自动判断。
    ''' </summary>
    Sub RefreshHoverState(Hovered As Boolean)
End Interface

''' <summary>
''' 悬停表现依赖指针在控件内的位置时（例如卡片头部可点击、需要切换光标）实现本接口。
''' </summary>
Public Interface IHoverPointerRefresh
    ''' <summary>
    ''' 滚动后按新的指针位置刷新与位置相关的悬停表现。
    ''' </summary>
    ''' <param name="LocalPoint">指针位置，已换算到该控件的坐标。</param>
    ''' <param name="Hovered">指针是否位于该控件之内。</param>
    Sub RefreshHoverPointer(LocalPoint As Point, Hovered As Boolean)
End Interface

Public Module ModHover

    ''' <summary>
    ''' 上一轮判定为悬停的控件链，用于把已经滚出指针的控件取消高亮。
    ''' </summary>
    Private LastHoverChain As New List(Of Control)

    ''' <summary>
    ''' 滚动后按指针位置重新计算一次悬停状态，包括悬停高亮、光标与（由调用方处理的）悬停提示。
    ''' <para/> 只处理指针命中的控件及其祖先：滚动一次要刷新几十次，
    ''' 遍历整棵可视树（每个控件还要做命中祖先判定与坐标换算）在元素多的页面上会直接把 UI 线程卡住。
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
            '收集新的悬停链：从命中元素一路往上，只保留实现了接口的控件
            Dim NewChain As New List(Of Control)
            Dim Current As Visual = Hit
            Do While Current IsNot Nothing
                Dim AsControl = TryCast(Current, Control)
                If AsControl IsNot Nothing AndAlso (TypeOf AsControl Is IHoverRefresh OrElse TypeOf AsControl Is IHoverPointerRefresh) Then
                    NewChain.Add(AsControl)
                End If
                Current = TryCast(Current.GetVisualParent(), Visual)
            Loop
            '把上一轮有、这一轮没有的控件取消悬停（滚动后指针没动，它们收不到 PointerExited）
            For Each Old In LastHoverChain
                If NewChain.Contains(Old) Then Continue For
                Try
                    '只实现 IHoverPointerRefresh 的控件用 DirectCast 会抛 InvalidCastException
                    TryCast(Old, IHoverRefresh)?.RefreshHoverState(False)
                Catch ex As Exception
                    Logger.Warn(ex, "滚动后取消单个控件的悬停状态失败")
                End Try
            Next
            '刷新当前悬停链
            For Each Item In NewChain
                Try
                    Dim HoverTarget = TryCast(Item, IHoverRefresh)
                    HoverTarget?.RefreshHoverState(True)
                    Dim PointerTarget = TryCast(Item, IHoverPointerRefresh)
                    If PointerTarget IsNot Nothing Then
                        Dim Local As Point? = Root.TranslatePoint(PositionInRoot, Item)
                        PointerTarget.RefreshHoverPointer(If(Local, New Point(0, 0)), True)
                    End If
                Catch ex As Exception
                    Logger.Warn(ex, "滚动后刷新单个控件的悬停状态失败")
                End Try
            Next
            LastHoverChain = NewChain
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
