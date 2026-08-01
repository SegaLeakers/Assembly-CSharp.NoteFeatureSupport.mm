using System;
using NoteFeatureSupport;

internal static class Program
{
    private static int Main()
    {
        try
        {
            // LCPackage is initialized by the host. This test only verifies that the
            // patch logger can forward or discard messages without touching local files.
            LCPackage.Log.Enabled = false;
            PatchLog.Enabled = true;
            PatchLog.WriteLine("NoteFeatureSupport.LogTests info");
            PatchLog.Warning("NoteFeatureSupport.LogTests warning");
            PatchLog.Error("NoteFeatureSupport.LogTests error");
            PatchLog.ErrorOnce("duplicate", "NoteFeatureSupport.LogTests duplicate");
            PatchLog.ErrorOnce("duplicate", "NoteFeatureSupport.LogTests duplicate");

            PatchLog.Enabled = false;
            PatchLog.Error("NoteFeatureSupport.LogTests disabled");

            Console.WriteLine("NoteFeatureSupport.LogTests: PASS");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("NoteFeatureSupport.LogTests: FAIL");
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
}
