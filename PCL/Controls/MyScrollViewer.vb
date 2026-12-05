Imports Avalonia.Controls.Presenters
Imports Avalonia.Controls.Primitives

Public Class MyScrollViewer
    Inherits ScrollViewer

    Public Property DeltaMult As Double = 1

    ''' <summary>
    ''' 是否始终为可能出现的滚动条预留空间。页面滚动通常需要预留以避免宽度跳动，短列表不需要。
    ''' </summary>
    Public Shared ReadOnly ReserveScrollBarSpaceProperty As StyledProperty(Of Boolean) =
        AvaloniaProperty.Register(Of MyScrollViewer, Boolean)(NameOf(ReserveScrollBarSpace), True)
    Public Property ReserveScrollBarSpace As Boolean
        Get
            Return GetValue(ReserveScrollBarSpaceProperty)
        End Get
        Set(value As Boolean)
            SetValue(ReserveScrollBarSpaceProperty, value)
        End Set
    End Property

    Private RealOffset As Double

    Public Sub New()
        AddHandler ScrollChanged, AddressOf MyScrollViewer_ScrollChanged
        '与原版 PreviewMouseWheel 一致：在隧道路由阶段截获滚轮。
        '否则内部的 ScrollContentPresenter 会先按默认的 50px 无动画跳转处理，滚轮一次只走一小段
        MyBase.AddHandler(PointerWheelChangedEvent, AddressOf MyScrollViewer_PreviewWheel, RoutingStrategies.Tunnel, True)
    End Sub

    Private Sub MyScrollViewer_PreviewWheel(sender As Object, e As PointerWheelEventArgs)
        If e.Delta.Y = 0 OrElse Bounds.Height = 0 OrElse ScrollBarMaximum.Y = 0 Then Return
        If IsInsideScrollableControl(e.Source) Then Return
        e.Handled = True
        PerformVerticalOffsetDelta(-e.Delta.Y * 120) 'Avalonia 每格为 1，WPF 为 120，保持与原版相同的滚动距离
    End Sub

    Private Shared Function IsInsideScrollableControl(Source As Object) As Boolean
        Dim Ctrl = TryCast(Source, Control)
        If Ctrl Is Nothing Then Return False
        '下拉框展开时的弹层是独立窗口，其中的滚轮不应该滚动页面
        Dim Top = TopLevel.GetTopLevel(Ctrl)
        If Top IsNot Nothing AndAlso TypeOf Top Is PopupRoot Then Return True
        If TypeOf Ctrl Is ComboBox Then Return DirectCast(Ctrl, ComboBox).IsDropDownOpen
        If TypeOf Ctrl Is TextBox Then Return DirectCast(Ctrl, TextBox).AcceptsReturn
        If TypeOf Ctrl Is ComboBoxItem Then Return True
        '命中元素本身可能不是这几种控件，向上找一层
        Dim Parent = Ctrl.Parent
        Do While Parent IsNot Nothing
            If TypeOf Parent Is ComboBox Then Return DirectCast(Parent, ComboBox).IsDropDownOpen
            If TypeOf Parent Is ComboBoxItem Then Return True
            Parent = TryCast(Parent, Control)?.Parent
        Loop
        Return False
    End Function

    Public Sub PerformVerticalOffsetDelta(Delta As Double)
        If ScrollBarMaximum.Y = 0 Then Return
        AniStart(
            AaDouble(
            Sub(AnimDelta As Object)
                RealOffset = Math.Clamp(RealOffset + CDbl(AnimDelta), 0, ScrollBarMaximum.Y)
                Offset = New Vector(Offset.X, RealOffset)
            End Sub, Delta * DeltaMult, 300, , New AniEaseOutFluent(6)))
    End Sub

    Private Sub MyScrollViewer_ScrollChanged(sender As Object, e As ScrollChangedEventArgs)
        RealOffset = Offset.Y
        If e.OffsetDelta.Y <> 0 OrElse e.ViewportDelta.Y <> 0 Then RefreshExtraBack()
        '滚动后按当前指针位置刷新悬停状态。放在 ScrollViewer 自己这里而不是主窗口，
        '这样弹层（独立 TopLevel）里的列表滚动也能正确刷新，不会卡住高亮
        Try
            If e.OffsetDelta.Y = 0 AndAlso e.OffsetDelta.X = 0 Then Return
            Dim Top = TopLevel.GetTopLevel(Me)
            Dim Frm = ModMain.FrmMain
            If Top Is Nothing OrElse Frm Is Nothing Then Return
            '指针位置取主窗口记录的最近位置，再换算到本控件所在的顶层（弹层与主窗口坐标系不同）
            Dim Pos As Point? = Frm.LastMousePosition
            If Top IsNot Frm Then Pos = Frm.TranslatePoint(Pos.Value, Top)
            If Pos.HasValue Then ModHover.RefreshAfterScroll(Top, Pos.Value)
        Catch ex As Exception
            Logger.Warn(ex, "滚动后刷新悬停状态失败")
        End Try
    End Sub

    Private RealContentPresenter As ScrollContentPresenter
    Private RootGrid As Grid

    Protected Overrides Sub OnApplyTemplate(e As TemplateAppliedEventArgs)
        MyBase.OnApplyTemplate(e)
        RealContentPresenter = e.NameScope.Find(Of ScrollContentPresenter)("PART_ContentPresenter")
        RootGrid = e.NameScope.Find(Of Grid)("PART_Root")
        UpdateScrollCapability()
        UpdateScrollBarGutter()
    End Sub

    ''' <summary>
    ''' 为自动显示的滚动条预留固定宽度，避免内容高度变化时页面宽度来回跳动。
    ''' 未预留时使用 Auto，让短列表不占位、长列表仍能显示滚动条。
    ''' </summary>
    Private Sub UpdateScrollBarGutter()
        If RootGrid Is Nothing OrElse RootGrid.ColumnDefinitions.Count < 2 Then Return
        Dim Width As GridLength
        Select Case VerticalScrollBarVisibility
            Case ScrollBarVisibility.Auto, ScrollBarVisibility.Visible
                Width = If(ReserveScrollBarSpace, New GridLength(10), GridLength.Auto)
            Case Else
                Width = New GridLength(0)
        End Select
        RootGrid.ColumnDefinitions(1).Width = Width
    End Sub

    ''' <summary>
    ''' 自定义模板没有绑定滚动能力标志，需要手动同步，否则内容会按视口高度裁剪而无法滚动。
    ''' </summary>
    Private Sub UpdateScrollCapability()
        If RealContentPresenter Is Nothing Then Return
        RealContentPresenter.CanVerticallyScroll = VerticalScrollBarVisibility <> ScrollBarVisibility.Disabled
        RealContentPresenter.CanHorizontallyScroll = HorizontalScrollBarVisibility <> ScrollBarVisibility.Disabled
    End Sub

    Protected Overrides Function MeasureOverride(availableSize As Size) As Size
        'ScrollViewer 会在模板应用后按自身状态重写这两个标志，测量前再同步一次
        UpdateScrollCapability()
        UpdateScrollBarGutter()
        Return MyBase.MeasureOverride(availableSize)
    End Function

    Protected Overrides Sub OnPropertyChanged(change As AvaloniaPropertyChangedEventArgs)
        MyBase.OnPropertyChanged(change)
        If change.Property.Name = "CanVerticallyScroll" OrElse change.Property.Name = "CanHorizontallyScroll" Then UpdateScrollCapability()
        If change.Property Is VerticalScrollBarVisibilityProperty OrElse change.Property Is ReserveScrollBarSpaceProperty Then UpdateScrollBarGutter()
        If change.Property Is IsVisibleProperty Then RefreshExtraBack()
    End Sub

    Private Shared Sub RefreshExtraBack()
        If FrmMain IsNot Nothing AndAlso FrmMain.BtnExtraBack IsNot Nothing Then FrmMain.BtnExtraBack.ShowRefresh()
    End Sub

End Class
