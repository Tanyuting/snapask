using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace SnapAsk;

public partial class MainWindow : Window
{
    private const int HotkeyId = 9001, WmHotkey = 0x0312;
    private readonly List<Bitmap> _captures = new();
    private HwndSource? _source;
    public MainWindow()
    {
        InitializeComponent();
        Mode.SelectedIndex = 0;
        Prompt.Text = BuildPrompt();
        SourceInitialized += (_, _) =>
        {
            _source = (HwndSource)PresentationSource.FromVisual(this)!;
            _source.AddHook(WindowProc);
            if (!Native.RegisterHotKey(_source.Handle, HotkeyId, Native.ModControl | Native.ModShift, (uint)KeyInterop.VirtualKeyFromKey(Key.S)))
                Status.Text = "全局快捷键被占用，请使用窗口中的截图按钮。";
        };
    }
    private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId) { Capture_Click(this, new RoutedEventArgs()); handled = true; }
        return IntPtr.Zero;
    }
    private void Capture_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        timer.Tick += (_, _) =>
        {
            timer.Stop(); using var overlay = new SelectionOverlay();
            if (overlay.ShowDialog() == Forms.DialogResult.OK && overlay.Selection.Width > 2 && overlay.Selection.Height > 2)
            {
                var shot = new Bitmap(overlay.Selection.Width, overlay.Selection.Height);
                using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(overlay.Selection.Location, System.Drawing.Point.Empty, overlay.Selection.Size);
                _captures.Add(shot); RefreshCaptures();
                Status.Text = $"已添加第 {_captures.Count} 张截图。";
            }
            WindowState = WindowState.Normal; Activate();
        };
        timer.Start();
    }
    private void Mode_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e) { if (Prompt is not null) Prompt.Text = BuildPrompt(); }
    private string BuildPrompt()
    {
        var mode = (Mode?.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "通用提问";
        var task = mode switch
        {
            "排查报错" => "请根据截图排查报错。先指出最可能的原因，再给出可执行的解决步骤；信息不足时说明还需要什么。",
            "分析操作流程" => "请按截图顺序还原操作流程，指出问题从哪一步开始，并给出下一步建议。不要猜测画面中看不到的信息。",
            "检查界面 / 设计" => "请检查界面中最影响使用的问题，最多列出三点，并给出具体改进建议。",
            "解释代码" => "请解释截图中可见的代码或终端输出。若有错误，请说明原因和修复方法；看不清时先询问。",
            "比较多张截图" or "总结与比较" => "请按截图编号和顺序进行比较，概括变化、差异或问题出现阶段，并给出结论。",
            "代码审查 / 重构" => "请审查截图中可见的代码，指出具体风险或可读性问题，并给出简洁的改进方案。没有足够上下文时先提问，不要臆测。",
            "翻译 / 术语解释" => "请翻译截图中可辨认的文字，并解释关键术语。保留原文中不确定或看不清的部分并向我确认，不要猜。",
            _ => "请先描述截图中的关键信息，再回答我的问题。给出清晰、可执行的建议；不确定时明确说明，不要猜测。"
        };
        return $"{task}\n\n我的补充（背景、目标、语言/框架，可选）：";
    }
    private void CopyPrompt_Click(object sender, RoutedEventArgs e) { try { System.Windows.Clipboard.SetText(Prompt.Text.Trim()); Status.Text = "提示词已复制。粘贴到 Gemini 后，再复制并粘贴截图。"; } catch (Exception ex) { Status.Text = $"复制失败：{ex.Message}"; } }
    private static BitmapSource ToImage(Bitmap bitmap) { var h = bitmap.GetHbitmap(); try { return Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); } finally { Native.DeleteObject(h); } }
    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (_captures.Count == 0) { Status.Text = "请先截取至少一张图片。"; return; }
        try { using var combined = CombineCaptures(); System.Windows.Clipboard.SetImage(ToImage(combined)); Status.Text = $"已复制 {_captures.Count} 张截图合并的长图，请粘贴到 Gemini。"; }
        catch (Exception ex) { Status.Text = $"复制失败：{ex.Message}"; }
    }
    private Bitmap CombineCaptures()
    {
        const int gap = 12, pad = 20; int width = Math.Max(800, _captures.Max(b => b.Width));
        using var measure = Graphics.FromImage(new Bitmap(1, 1));
        using var font = new System.Drawing.Font(new System.Drawing.FontFamily("Segoe UI"), 18, System.Drawing.FontStyle.Regular);
        var promptText = $"SnapAsk · {_captures.Count} 张截图\n\n{Prompt.Text.Trim()}";
        var measured = measure.MeasureString(promptText, font, width - pad * 2);
        int headerHeight = (int)Math.Ceiling(measured.Height) + pad * 2 + gap;
        // Reserve the 38px label row drawn before every screenshot, otherwise
        // the final image is clipped from the bottom of the composite bitmap.
        int height = headerHeight + _captures.Sum(b => b.Height) + gap * _captures.Count + 38 * _captures.Count;
        var result = new Bitmap(width, height); using var g = Graphics.FromImage(result); g.Clear(Color.White);
        g.FillRectangle(new SolidBrush(Color.FromArgb(240, 244, 255)), 0, 0, width, headerHeight - gap);
        g.DrawString(promptText, font, Brushes.Black, new RectangleF(pad, pad, width - pad * 2, headerHeight - pad));
        int y = headerHeight;
        using var labelFont = new System.Drawing.Font(new System.Drawing.FontFamily("Segoe UI"), 14, System.Drawing.FontStyle.Bold);
        for (int i = 0; i < _captures.Count; i++) { g.DrawString($"截图 {i + 1}", labelFont, Brushes.DarkSlateBlue, pad, y + 8); y += 38; g.DrawImageUnscaled(_captures[i], 0, y); y += _captures[i].Height + gap; }
        return result;
    }
    private void RefreshCaptures()
    {
        ThumbnailPanel.Children.Clear();
        Preview.Source = _captures.Count == 0 ? null : ToImage(_captures[^1]);
        EmptyState.Visibility = _captures.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShotCount.Text = $"{_captures.Count} 张截图 · 再按 Ctrl+Shift+S 添加";
        for (int i = 0; i < _captures.Count; i++)
        {
            int index = i; var tile = new System.Windows.Controls.StackPanel { Margin = new Thickness(0, 0, 8, 0), Width = 120 };
            tile.Children.Add(new System.Windows.Controls.TextBlock { Text = $"截图 {i + 1}", FontWeight = FontWeights.SemiBold, Foreground = System.Windows.Media.Brushes.SlateBlue });
            tile.Children.Add(new System.Windows.Controls.Image { Source = ToImage(_captures[i]), Width = 112, Height = 64, Stretch = System.Windows.Media.Stretch.UniformToFill });
            var actions = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var up = new System.Windows.Controls.Button { Content = "↑", Padding = new Thickness(6, 2, 6, 2), IsEnabled = i > 0, ToolTip = "向前移动" };
            up.Click += (_, _) => { (_captures[index - 1], _captures[index]) = (_captures[index], _captures[index - 1]); RefreshCaptures(); };
            var down = new System.Windows.Controls.Button { Content = "↓", Padding = new Thickness(6, 2, 6, 2), IsEnabled = i < _captures.Count - 1, ToolTip = "向后移动" };
            down.Click += (_, _) => { (_captures[index + 1], _captures[index]) = (_captures[index], _captures[index + 1]); RefreshCaptures(); };
            var remove = new System.Windows.Controls.Button { Content = "×", Padding = new Thickness(6, 2, 6, 2), ToolTip = "删除这张" };
            remove.Click += (_, _) => { _captures[index].Dispose(); _captures.RemoveAt(index); RefreshCaptures(); };
            actions.Children.Add(up); actions.Children.Add(down); actions.Children.Add(remove); tile.Children.Add(actions); ThumbnailPanel.Children.Add(tile);
        }
    }
    private void Clear_Click(object sender, RoutedEventArgs e) { foreach (var shot in _captures) shot.Dispose(); _captures.Clear(); RefreshCaptures(); Status.Text = ""; }
    protected override void OnClosed(EventArgs e) { if (_source is not null) { Native.UnregisterHotKey(_source.Handle, HotkeyId); _source.RemoveHook(WindowProc); } foreach (var shot in _captures) shot.Dispose(); base.OnClosed(e); }
}

internal sealed class SelectionOverlay : Forms.Form
{
    private System.Drawing.Point _start; private bool _dragging; public Rectangle Selection { get; private set; }
    public SelectionOverlay() { Bounds = Forms.SystemInformation.VirtualScreen; FormBorderStyle = Forms.FormBorderStyle.None; TopMost = true; ShowInTaskbar = false; DoubleBuffered = true; Cursor = Forms.Cursors.Cross; BackColor = Color.Black; Opacity = .28; }
    protected override void OnMouseDown(Forms.MouseEventArgs e) { _start = PointToScreen(e.Location); _dragging = true; }
    protected override void OnMouseMove(Forms.MouseEventArgs e) { if (_dragging) { var end = PointToScreen(e.Location); Selection = new Rectangle(Math.Min(_start.X,end.X),Math.Min(_start.Y,end.Y),Math.Abs(end.X-_start.X),Math.Abs(end.Y-_start.Y)); Invalidate(); } }
    protected override void OnMouseUp(Forms.MouseEventArgs e) { _dragging = false; DialogResult = Forms.DialogResult.OK; Close(); }
    protected override void OnPaint(Forms.PaintEventArgs e) { base.OnPaint(e); if (Selection.Width > 0) { var local = Selection; local.Offset(-Left,-Top); using var pen = new Pen(Color.DodgerBlue,2); e.Graphics.DrawRectangle(pen,local); } }
    protected override bool ProcessCmdKey(ref Message msg, Forms.Keys keyData) { if (keyData == Forms.Keys.Escape) { DialogResult = Forms.DialogResult.Cancel; Close(); return true; } return base.ProcessCmdKey(ref msg,keyData); }
}
internal static class Native
{
    internal const uint ModControl=0x0002, ModShift=0x0004;
    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr hWnd,int id,uint modifiers,uint key);
    [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hWnd,int id);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr hObject);
}



