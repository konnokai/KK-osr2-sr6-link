using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KKOsr2Sr6Link.Wpf.Engine;
using KKOsr2Sr6Link.Wpf.Localization;

namespace KKOsr2Sr6Link.Wpf;

/// <summary>
/// Selects a shared profile from a paged preview gallery. A tile opens a centered confirmation
/// with load, cancel and delete; loading returns the key and MainWindow binds it.
/// </summary>
public partial class ProfileSelectorWindow : Window
{
    private const int ProfilesPerPage = 12;
    private const uint MonitorDefaultToNearest = 2;
    private static readonly Size[] ResolutionSteps =
    {
        new(3840, 2160), new(2560, 1440), new(1920, 1080), new(1600, 900),
        new(1366, 768), new(1280, 720), new(1024, 576),
    };

    private readonly string _gameRoot;
    private readonly List<string> _profiles;
    private readonly string _selectedKey;
    private string _pendingKey = "";
    private int _page;
    private int _wheelDelta;

    private int PageCount => Math.Max(1, (_profiles.Count + ProfilesPerPage - 1) / ProfilesPerPage);

    public string? SelectedProfileKey { get; private set; }

    public ProfileSelectorWindow(Window owner, string gameRoot, IReadOnlyList<string> profiles, string selectedKey)
    {
        InitializeComponent();
        Owner = owner;
        _gameRoot = gameRoot;
        _profiles = profiles.ToList();
        _selectedKey = selectedKey;

        int selectedIndex = _profiles.IndexOf(selectedKey);
        _page = selectedIndex < 0 ? 0 : selectedIndex / ProfilesPerPage;
        ApplyDefaultSize(owner);
        ShowPage();
    }

    /// <summary>Returns the largest common resolution below the current monitor resolution.</summary>
    public static Size SelectDefaultPixelSize(double screenWidth, double screenHeight)
    {
        foreach (var step in ResolutionSteps)
            if (step.Width <= screenWidth && step.Height <= screenHeight &&
                (step.Width < screenWidth || step.Height < screenHeight))
                return step;

        return new Size(Math.Max(1, screenWidth), Math.Max(1, screenHeight));
    }

    private void ApplyDefaultSize(Window owner)
    {
        var handle = new WindowInteropHelper(owner).Handle;
        var monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
        {
            var desired = SelectDefaultPixelSize(info.Monitor.Width, info.Monitor.Height);
            double pixelWidth = Math.Min(desired.Width, info.Work.Width);
            double pixelHeight = Math.Min(desired.Height, info.Work.Height);
            var dpi = VisualTreeHelper.GetDpi(owner);
            Width = pixelWidth / dpi.DpiScaleX;
            Height = pixelHeight / dpi.DpiScaleY;
            return;
        }

        Width = SystemParameters.WorkArea.Width;
        Height = SystemParameters.WorkArea.Height;
    }

    private void ShowPage()
    {
        int pageCount = PageCount;
        _page = Math.Clamp(_page, 0, pageCount - 1);
        ProfileGrid.ItemsSource = _profiles.Skip(_page * ProfilesPerPage).Take(ProfilesPerPage)
            .Select(key => new ProfileTile(
                key,
                LoadBitmap(AxisInfo.ProfilePreviewPath(_gameRoot, key)),
                string.Equals(key, _selectedKey, StringComparison.Ordinal)))
            .ToList();
        PageLabel.Text = Loc.T("L.ProfilePage", _page + 1, pageCount);
        PreviousPageButton.IsEnabled = _page > 0;
        NextPageButton.IsEnabled = _page + 1 < pageCount;
    }

    private void ProfileTile_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is not ProfileTile tile) return;
        _pendingKey = tile.Key;
        ConfirmPreview.Source = tile.Preview;
        ConfirmKeyLabel.Text = tile.Key;
        // 刪掉目前綁定的 profile 不會解除綁定，下次存檔又會把它寫回來，所以不給刪
        ConfirmDeleteButton.IsEnabled = !string.Equals(tile.Key, _selectedKey, StringComparison.Ordinal);
        ConfirmPanel.Visibility = Visibility.Visible;
        ConfirmLoadButton.Focus();
    }

    private void ConfirmLoad_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_pendingKey)) return;
        SelectedProfileKey = _pendingKey;
        DialogResult = true;
    }

    private void ConfirmCancel_Click(object sender, RoutedEventArgs e) => HideConfirm();

    private void ConfirmDelete_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_pendingKey)) return;
        if (MessageBox.Show(this, Loc.T("L.DeleteProfileConfirm", _pendingKey), Loc.T("L.DeleteProfile"),
                MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK)
            return;
        try { SceneFiles.DeleteProfile(_gameRoot, _pendingKey); }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("L.DeleteProfile"), MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _profiles.Remove(_pendingKey);
        HideConfirm();
        ShowPage();
    }

    private void HideConfirm()
    {
        _pendingKey = "";
        ConfirmPreview.Source = null;
        ConfirmPanel.Visibility = Visibility.Collapsed;
    }

    private void PreviousPage_Click(object sender, RoutedEventArgs e) => MovePage(-1);

    private void NextPage_Click(object sender, RoutedEventArgs e) => MovePage(1);

    // 觸控板一次只給幾十，累積到一格（120）才翻頁，不然輕輕一滑就跳好幾頁
    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        if (ConfirmPanel.Visibility == Visibility.Visible || e.Delta == 0) return;
        _wheelDelta += e.Delta;
        if (Math.Abs(_wheelDelta) < 120) return;
        MovePage(_wheelDelta > 0 ? -1 : 1);
        _wheelDelta = 0;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ConfirmPanel.Visibility != Visibility.Visible || e.Key != Key.Escape) return;
        HideConfirm();
        e.Handled = true;
    }

    private void MovePage(int delta)
    {
        int pageCount = PageCount;
        int page = Math.Clamp(_page + delta, 0, pageCount - 1);
        if (page == _page) return;
        _page = page;
        ShowPage();
    }

    private static BitmapImage? LoadBitmap(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.UriSource = new Uri(path);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch { return null; }
    }

    private sealed record ProfileTile(string Key, BitmapImage? Preview, bool IsSelected);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr windowHandle, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
