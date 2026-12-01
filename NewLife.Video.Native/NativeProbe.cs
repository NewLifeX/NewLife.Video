using System.Runtime.InteropServices;

namespace NewLife.Video.Native;

/// <summary>跨平台原生库加载探测（native 包内部使用）</summary>
internal static class NativeProbe
{
    /// <summary>尝试加载原生库</summary>
    /// <param name="name">库文件名</param>
    /// <returns>可加载返回 true</returns>
    public static Boolean TryLoad(String name)
    {
        if (String.IsNullOrEmpty(name)) return false;

        try
        {
#if NETCOREAPP || NET5_0_OR_GREATER
            return NativeLibrary.TryLoad(name, out _);
#else
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return LoadLibrary(name) != IntPtr.Zero;

            foreach (var dir in new[] { "/usr/lib", "/usr/lib64", "/usr/local/lib", "/lib", "/lib64" })
            {
                if (File.Exists(Path.Combine(dir, name))) return true;
            }
            return false;
#endif
        }
        catch
        {
            return false;
        }
    }

    /// <summary>尝试读取库版本（无法解析时返回 null）</summary>
    /// <param name="name">库文件名</param>
    /// <returns>版本号字符串</returns>
    public static String GetVersion(String name)
    {
        // 版本探测依赖各库导出符号，未实现时返回 null 表示未知，避免虚构版本
        _ = name;
        return null;
    }

#if !NETCOREAPP && !NET5_0_OR_GREATER
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadLibrary(String fileName);
#endif
}
