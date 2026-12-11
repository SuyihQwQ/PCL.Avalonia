Imports System.IO
Imports Avalonia.Media.Imaging
Imports Avalonia.Platform
Imports SkiaSharp

''' <summary>
''' 旋转与翻转方式，取值与 System.Drawing.RotateFlipType 一致。
''' </summary>
Public Enum RotateFlipType
    RotateNoneFlipNone = 0
    Rotate90FlipNone = 1
    Rotate180FlipNone = 2
    Rotate270FlipNone = 3
    RotateNoneFlipX = 4
    Rotate90FlipX = 5
    Rotate180FlipX = 6
    Rotate270FlipX = 7
    Rotate180FlipXY = 0
    Rotate270FlipXY = 1
    RotateNoneFlipXY = 2
    Rotate90FlipXY = 3
    RotateNoneFlipY = 6
    Rotate90FlipY = 7
    Rotate180FlipY = 4
    Rotate270FlipY = 5
End Enum

''' <summary>
''' 一个万能的自动图片类型转换工具类。
''' </summary>
Public Class MyBitmap
    Implements IImage

    ''' <summary>
    ''' 存储的图片。
    ''' </summary>
    Public Property Pic As SKBitmap

    Private Shared ReadOnly ResourceCache As New ConcurrentDictionary(Of String, SKBitmap)
    ''' 图片缓存上限。资源图标、皮肤等解码后的位图不会自己消失，
    ''' 长时间浏览下载页会一直堆积，这里做个简单的 LRU 上限。'''
    Private Const ResourceCacheLimit As Integer = 96
    Private Shared ReadOnly ResourceCacheOrder As New ConcurrentQueue(Of String)
    ''' 已转换成 Avalonia 位图的缓存，按图片路径共享。
    ''' SKBitmap 转 Bitmap 要整张重新编码成 PNG，一张几毫秒，列表里几十上百个图标累加起来非常可观；
    ''' 而且同一张 SKBitmap 被多个 MyBitmap 共享，并发编码并不安全。这里按路径缓存并串行化转换。'''
    Private Shared ReadOnly ConvertedCache As New ConcurrentDictionary(Of String, Bitmap)
    Private Shared ReadOnly ConvertedOrder As New ConcurrentQueue(Of String)
    Private Shared ReadOnly ConvertLock As New Object
    Private Const ConvertedCacheLimit As Integer = 128
    ''' 当前实例对应的图片路径，用于共享转换结果；通过位图对象构造时为空。'''
    Private _CacheKey As String

    ''' 当前缓存的图片数量，供测试与日志使用。'''
    Public Shared ReadOnly Property ResourceCacheCount As Integer
        Get
            Return ResourceCache.Count
        End Get
    End Property

    ''' 插入缓存并在超过上限时淘汰最早写入的条目。
    ''' <para/> 淘汰时**绝不能** Dispose 位图：缓存里的 SKBitmap 可能正被某个 MyImage 绘制，
    ''' 释放其原生内存会导致 Skia 访问已释放内存，表现为界面卡死或直接崩溃。
    ''' 这里只从字典里移除引用，真正的原生内存由 GC 在确认无人引用后通过终结器释放。'''
    Private Shared Function AddResourceCache(Key As String, Value As SKBitmap) As SKBitmap
        ResourceCache(Key) = Value
        ResourceCacheOrder.Enqueue(Key)
        Do While ResourceCache.Count > ResourceCacheLimit
            Dim Oldest As String = Nothing
            If Not ResourceCacheOrder.TryDequeue(Oldest) Then Exit Do
            If Oldest = Key Then Continue Do
            Dim Removed As SKBitmap = Nothing
            ResourceCache.TryRemove(Oldest, Removed)
        Loop
        Return Value
    End Function


    Public Shared Sub ClearResourceCache()
        Try
            Dim Count As Integer = 0
            For Each Pair In ResourceCache.ToArray()
                '同样不 Dispose：图片可能仍在显示，交给 GC 回收
                If ResourceCache.TryRemove(Pair.Key, Nothing) Then Count += 1
            Next
            Do While ResourceCacheOrder.TryDequeue(Nothing)
            Loop
            If Count > 0 Then Logger.Info($"已释放 {Count} 张图片缓存")
        Catch ex As Exception
            Logger.Warn(ex, "释放图片缓存失败")
        End Try
    End Sub

#Region "转换"

    Public Shared Widening Operator CType(Image As MyBitmap) As Bitmap
        If Image Is Nothing Then Return Nothing
        Return Image.ToBitmap()
    End Operator

    Public Shared Widening Operator CType(Image As MyBitmap) As ImageBrush
        If Image Is Nothing Then Return Nothing
        Return New ImageBrush(Image.ToBitmap())
    End Operator

    Public Shared Widening Operator CType(Image As ImageBrush) As MyBitmap
        If Image Is Nothing Then Return Nothing
        If TypeOf Image.Source Is Bitmap Then Return New MyBitmap(CType(Image.Source, Bitmap))
        Return Nothing
    End Operator

    Private _CachedBitmap As Bitmap

    ''' <summary>
    ''' 转换为 Avalonia 的图片对象。结果会被缓存。
    ''' </summary>
    Public Function ToBitmap() As Bitmap
        If Pic Is Nothing Then Return Nothing
        If _CachedBitmap IsNot Nothing Then Return _CachedBitmap
        If _CacheKey IsNot Nothing Then
            Dim Existing As Bitmap = Nothing
            If ConvertedCache.TryGetValue(_CacheKey, Existing) Then
                _CachedBitmap = Existing
                Return Existing
            End If
        End If
        '同一张 SKBitmap 可能被多个实例共享，编码必须串行，否则会并发访问同一份 Skia 数据
        SyncLock ConvertLock
            If _CachedBitmap IsNot Nothing Then Return _CachedBitmap
            If _CacheKey IsNot Nothing Then
                Dim Existing As Bitmap = Nothing
                If ConvertedCache.TryGetValue(_CacheKey, Existing) Then
                    _CachedBitmap = Existing
                    Return Existing
                End If
            End If
            Using MS As New MemoryStream()
                Pic.Encode(MS, SKEncodedImageFormat.Png, 100)
                MS.Position = 0
                _CachedBitmap = New Bitmap(MS)
            End Using
            If _CacheKey IsNot Nothing Then AddConvertedCache(_CacheKey, _CachedBitmap)
        End SyncLock
        Return _CachedBitmap
    End Function

    '插入转换结果并在超过上限时淘汰（同样不 Dispose，可能仍在显示）
    Private Shared Sub AddConvertedCache(Key As String, Value As Bitmap)
        ConvertedCache(Key) = Value
        ConvertedOrder.Enqueue(Key)
        Do While ConvertedCache.Count > ConvertedCacheLimit
            Dim Oldest As String = Nothing
            If Not ConvertedOrder.TryDequeue(Oldest) Then Exit Do
            If Oldest = Key Then Continue Do
            ConvertedCache.TryRemove(Oldest, Nothing)
        Loop
    End Sub

    '清空共享的转换缓存，下次用到时重新转换
    Public Shared Sub ClearConvertedCache()
        Try
            For Each Pair In ConvertedCache.ToArray()
                ConvertedCache.TryRemove(Pair.Key, Nothing)
            Next
            Do While ConvertedOrder.TryDequeue(Nothing)
            Loop
        Catch ex As Exception
            Logger.Warn(ex, "清空图片转换缓存失败")
        End Try
    End Sub

    Public ReadOnly Property Size As Avalonia.Size Implements IImage.Size
        Get
            Dim Source = ToBitmap()
            Return If(Source Is Nothing, New Avalonia.Size(0, 0), Source.Size)
        End Get
    End Property

    Public Sub Draw(Context As DrawingContext, DestRect As Avalonia.Rect, SourceRect As Avalonia.Rect) Implements IImage.Draw
        Dim Source As IImage = ToBitmap()
        If Source IsNot Nothing Then Source.Draw(Context, DestRect, SourceRect)
    End Sub

#End Region

#Region "构造"

    Public Sub New()
    End Sub

    Public Sub New(FilePathOrResourceName As String)
        If String.IsNullOrEmpty(FilePathOrResourceName) Then Throw New ArgumentException("图片路径为空", NameOf(FilePathOrResourceName))
        Try
            FilePathOrResourceName = FilePathOrResourceName.Replace("pack://application:,,,/images/", PathImage)
            If FilePathOrResourceName.StartsWithF(PathImage) Then
                ' 使用缓存
                Dim Cached As SKBitmap = Nothing
                If Not ResourceCache.TryGetValue(FilePathOrResourceName, Cached) Then
                    Using Stream As Stream = AssetLoader.Open(New Uri(FilePathOrResourceName))
                        Cached = SKBitmap.Decode(Stream)
                    End Using
                    If Cached IsNot Nothing Then AddResourceCache(FilePathOrResourceName, Cached)
                End If
                Pic = Cached
                _CacheKey = FilePathOrResourceName
            Else
                ' 一次性读入内存，避免长期占用文件
                ' File.ReadAllBytes 不会转换 Windows 分隔符，非 Windows 上会找不到文件
                Pic = SKBitmap.Decode(FileUtils.ReadAsBytes(FilePathOrResourceName))
            End If
            If Pic Is Nothing Then Throw New ArgumentException("图片格式不支持，或图片文件损坏")
        Catch ex As Exception
            Pic = Nothing
            If TypeOf ex Is ArgumentException Then
                Throw New Exception($"图片格式不支持，或图片文件损坏（{FilePathOrResourceName}）", ex)
            Else
                Throw New Exception($"加载 MyBitmap 意外失败（{FilePathOrResourceName}）", ex)
            End If
        End Try
    End Sub

    Public Sub New(Image As SKBitmap)
        Pic = Image
    End Sub

    Public Sub New(Image As Bitmap)
        Pic = DecodeAvaloniaBitmap(Image)
    End Sub

    Public Sub New(Image As IImage)
        If Image Is Nothing Then Throw New ArgumentNullException(NameOf(Image))
        If TypeOf Image Is Bitmap Then
            Pic = DecodeAvaloniaBitmap(Image)
        Else
            Throw New NotSupportedException($"不支持将 {Image.GetType().Name} 转换为 MyBitmap")
        End If
    End Sub

    Public Sub New(Image As ImageBrush)
        If Image Is Nothing Then Return
        Dim Source As IImage = TryCast(Image.Source, IImage)
        If Source Is Nothing Then Throw New ArgumentException("图片画刷没有有效的图片源", NameOf(Image))
        Pic = New MyBitmap(Source).Pic
    End Sub

    Private Shared Function DecodeAvaloniaBitmap(Image As Bitmap) As SKBitmap
        If Image Is Nothing Then Return Nothing
        Using MS As New MemoryStream()
            Image.Save(MS)
            MS.Position = 0
            Return SKBitmap.Decode(MS)
        End Using
    End Function

#End Region

#Region "处理"

    ''' <summary>
    ''' 获取裁切的图片，这个方法不会导致原对象改变且会返回一个新的对象。
    ''' </summary>
    Public Function Clip(X As Integer, Y As Integer, Width As Integer, Height As Integer) As MyBitmap
        Width = Math.Max(Width, 1)
        Height = Math.Max(Height, 1)
        X = Math.Clamp(X, 0, Math.Max(Pic.Width - 1, 0))
        Y = Math.Clamp(Y, 0, Math.Max(Pic.Height - 1, 0))
        Width = Math.Min(Width, Pic.Width - X)
        Height = Math.Min(Height, Pic.Height - Y)
        Dim Result As New SKBitmap(New SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul))
        If Not Pic.ExtractSubset(Result, New SKRectI(X, Y, X + Width, Y + Height)) Then
            Using Canvas As New SKCanvas(Result)
                Canvas.Clear(SKColors.Transparent)
                Canvas.DrawBitmap(Pic, New SKRect(X, Y, X + Width, Y + Height), New SKRect(0, 0, Width, Height), Nothing)
            End Using
        End If
        Return New MyBitmap(Result)
    End Function

    ''' <summary>
    ''' 获取旋转或翻转后的图片，这个方法不会导致原对象改变且会返回一个新的对象。
    ''' </summary>
    Public Function RotateFlip(Type As RotateFlipType) As MyBitmap
        Dim Value = CInt(Type)
        Dim Angle = (Value And 3) * 90
        Dim FlipX = (Value And 4) <> 0
        Dim SourceWidth = Pic.Width
        Dim SourceHeight = Pic.Height
        Dim OutWidth = If(Angle = 90 OrElse Angle = 270, SourceHeight, SourceWidth)
        Dim OutHeight = If(Angle = 90 OrElse Angle = 270, SourceWidth, SourceHeight)
        Dim Result As New SKBitmap(New SKImageInfo(OutWidth, OutHeight, SKColorType.Bgra8888, SKAlphaType.Premul))
        Using Canvas As New SKCanvas(Result)
            Canvas.Clear(SKColors.Transparent)
            Canvas.Translate(OutWidth / 2.0F, OutHeight / 2.0F)
            Canvas.RotateDegrees(Angle)
            If FlipX Then Canvas.Scale(-1, 1)
            Canvas.Translate(-SourceWidth / 2.0F, -SourceHeight / 2.0F)
            Canvas.DrawBitmap(Pic, 0, 0, Nothing)
        End Using
        Return New MyBitmap(Result)
    End Function

    ''' <summary>
    ''' 将图像保存到文件。
    ''' </summary>
    Public Sub Save(FilePath As String)
        Using Stream = FileUtils.CreateAsStream(FilePath)
            Pic.Encode(Stream, SKEncodedImageFormat.Png, 100)
        End Using
    End Sub

#End Region

End Class
