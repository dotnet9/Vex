using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AwAUI.HarmonyOS;
using AwAUI.HarmonyOS.Interop;

namespace Vex.HarmonyOS;

public static unsafe class HarmonyEntry
{
    [UnmanagedCallersOnly(EntryPoint = "awaui_ohos_app_init", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Init(int width, int height, double density, OhosHostCallbacks* callbacks)
    {
        try
        {
            VexHost.InitializeLogging();
            VexHost.PrepareFramework();
            return OhosAppBuilder.Create()
                .ConfigureHost((host, _) => VexHost.Configure(host))
                .InitApplication(width, height, density, callbacks, _ => new VexApplication());
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Error("[HarmonyEntry] initialization failed.", error);
            return -1;
        }
    }
}
