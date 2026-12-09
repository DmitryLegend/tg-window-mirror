using System.Runtime.InteropServices;

namespace TgWindowMirror;

static class Glass
{
    [StructLayout(LayoutKind.Sequential)]
    struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    const int WcaAccentPolicy = 19;
    const int AccentAcrylicBlurBehind = 4;
    const int DwmwaUseImmersiveDarkMode = 20;
    const int DwmwaUseImmersiveDarkModeLegacy = 19;
    const int DwmwaWindowCornerPreference = 33;

    public static void ApplyAcrylic(Form form)
    {
        var accent = new AccentPolicy
        {
            AccentState = AccentAcrylicBlurBehind,
            AccentFlags = 2,
            // AABBGGRR: полупрозрачный тёмный тинт поверх блюра (iOS-подобное стекло)
            GradientColor = unchecked((int)0x99181214),
        };
        int size = Marshal.SizeOf<AccentPolicy>();
        IntPtr memory = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, memory, false);
            var data = new WindowCompositionAttributeData { Attribute = WcaAccentPolicy, Data = memory, SizeOfData = size };
            SetWindowCompositionAttribute(form.Handle, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }

        int round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(form.Handle, DwmwaWindowCornerPreference, ref round, sizeof(int));
    }

    public static void DarkTitleBar(Form form)
    {
        int dark = 1;
        if (DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkModeLegacy, ref dark, sizeof(int));
    }
}
