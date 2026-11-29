using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Xunit;
using static Avalonia.IntegrationTests.Win32.UnmanagedMethods;

namespace Avalonia.IntegrationTests.Win32;

public sealed class WindowMinMaxSizeTests : IDisposable
{
    private const int MinClientWidth = 320;
    private const int MinClientHeight = 240;
    private const int MaxClientWidth = 640;
    private const int MaxClientHeight = 480;

    private Window? _window;

    private Window Window
    {
        get
        {
            Assert.NotNull(_window);
            return _window;
        }
    }

    public static MatrixTheoryData<int, bool> Screens
        => new(Enumerable.Range(0, GetSystemMetrics(SM_CMONITORS)), [true, false]);

    private async Task InitWindowAsync(int screenIndex, bool extendClientArea)
    {
        Assert.Null(_window);

        _window = new Window
        {
            ExtendClientAreaToDecorationsHint = extendClientArea,
            Width = 480,
            Height = 360,
            MinWidth = MinClientWidth,
            MinHeight = MinClientHeight,
            MaxWidth = MaxClientWidth,
            MaxHeight = MaxClientHeight,
            WindowStartupLocation = WindowStartupLocation.Manual
        };

        var screenCenter = _window.Screens.All[screenIndex].Bounds.Center;
        _window.Position = new PixelPoint(screenCenter.X - 240, screenCenter.Y - 180);

        _window.Show();

        await Window.WhenLoadedAsync();
    }

    private void SetWin32WindowSize(int width, int height)
    {
        var platformHandle = Window.TryGetPlatformHandle();
        Assert.NotNull(platformHandle);

        Assert.True(SetWindowPos(
            platformHandle.Handle,
            IntPtr.Zero,
            0,
            0,
            width,
            height,
            SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE));
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public async Task Client_Size_Can_Shrink_Exactly_To_Min_Size(int screenIndex, bool extendClientArea)
    {
        await InitWindowAsync(screenIndex, extendClientArea);

        SetWin32WindowSize(1, 1);

        var expected = PixelSize.FromSize(new Size(MinClientWidth, MinClientHeight), Window.RenderScaling);
        Assert.Equal(expected, Window.GetWin32ClientSize());
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public async Task Client_Size_Can_Grow_Exactly_To_Max_Size(int screenIndex, bool extendClientArea)
    {
        await InitWindowAsync(screenIndex, extendClientArea);

        SetWin32WindowSize(10000, 10000);

        var expected = PixelSize.FromSize(new Size(MaxClientWidth, MaxClientHeight), Window.RenderScaling);
        Assert.Equal(expected, Window.GetWin32ClientSize());
    }

    public void Dispose()
        => _window?.Close();
}
