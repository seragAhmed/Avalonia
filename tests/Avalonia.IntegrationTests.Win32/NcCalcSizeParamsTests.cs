using System;
using System.Runtime.InteropServices;
using Xunit;
using Win32UnmanagedMethods = Avalonia.Win32.Interop.UnmanagedMethods;

namespace Avalonia.IntegrationTests.Win32;

public class NcCalcSizeParamsTests
{
    [Fact]
    public void NCCALCSIZE_PARAMS_Has_Native_Size()
    {
        // Three RECTs followed by a pointer to a WINDOWPOS.
        var expectedSize = 3 * Marshal.SizeOf<Win32UnmanagedMethods.RECT>() + IntPtr.Size;

        Assert.Equal(expectedSize, Marshal.SizeOf<Win32UnmanagedMethods.NCCALCSIZE_PARAMS>());
    }
}
