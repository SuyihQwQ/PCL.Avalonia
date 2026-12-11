Imports Avalonia.VisualTree

Public Class LazyLoadBehavior

    ''' <summary>
    ''' 指定首次进入 ScrollViewer 的可视范围时执行的操作。
    ''' </summary>
    Public Shared Sub OnFirstEnterScrollViewerViewport(Obj As AvaloniaObject, Value As Action)
        Obj.SetValue(IsInViewportProperty, Value)
    End Sub

    Private Shared ReadOnly IsInViewportProperty As AttachedProperty(Of Action) =
        AvaloniaProperty.RegisterAttached(Of LazyLoadBehavior, Control, Action)("IsInViewport", Nothing)

    Shared Sub New()
        IsInViewportProperty.Changed.AddClassHandler(Of Control)(AddressOf OnIsInViewportChanged)
    End Sub

    Private Shared Sub OnIsInViewportChanged(Element As Control, e As AvaloniaPropertyChangedEventArgs)
        Dim Value = TryCast(e.NewValue, Action)
        If Element Is Nothing OrElse Value Is Nothing Then Return

        Dim Handled As Boolean = False
        'LayoutUpdated 是整棵可视树共用的全局事件，每次布局都会触发一次。
        '列表里每个待实例化的元素都会挂一个处理程序，若每次都在里面向上遍历找 ScrollViewer，
        '元素一多滚动时就会变成明显的额外开销，因此缓存查找结果。
        Dim CachedScroll As ScrollViewer = Nothing
        Dim Handler As EventHandler =
        Sub()
            If Handled Then Return
            '判断元素是否可见
            If Element.Bounds.Width < Double.Epsilon Then Return
            If Not Element.IsEffectivelyVisible Then Return
            '判断是否在 ScrollViewer 的可视区域内
            If CachedScroll Is Nothing Then CachedScroll = Element.FindAncestorOfType(Of ScrollViewer)()
            Dim Scroll = CachedScroll
            If Scroll Is Nothing Then Return
            Dim Position = Element.TranslatePoint(New Point(0, 0), Scroll)
            If Position Is Nothing Then Return
            'ScrollViewer.Viewport 在所有情况下均为 0，因此使用其自身尺寸作为视口
            Dim ElementRect As New Rect(Position.Value, Element.Bounds.Size)
            Dim ViewportRect As New Rect(Scroll.Bounds.Size)
            If Not ViewportRect.Intersects(ElementRect) Then Return
            '执行
            Handled = True
            RemoveHandler Element.LayoutUpdated, Handler
            Value.Invoke()
        End Sub
        AddHandler Element.LayoutUpdated, Handler
    End Sub

End Class
