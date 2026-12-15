using System;
using System.Collections.Generic;

namespace NecroLens.util;

/// <summary>每幀路徑的例外：同一處、同型別、同訊息只記第一次；記過的鍵超過上限後，新的照常每次都記。</summary>
internal static class ErrorOnce
{
    private const int MaxKeys = 64;
    private static readonly HashSet<string> Logged = new();

    public static void Log(Exception e, string context)
    {
        var key = $"{context}|{e.GetType().FullName}|{e.TargetSite?.Name}|{e.Message}";
        lock (Logged)
        {
            if (Logged.Contains(key)) return;
            if (Logged.Count < MaxKeys) Logged.Add(key);
        }

        PluginLog.Error(e, context);
    }
}
