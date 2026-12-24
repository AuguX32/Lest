using System.Globalization;
using System.IO;

namespace Lest;

/// Allège les applis restées ouvertes : Windows compresse leur mémoire inactive tout de suite,
/// et pendant la partie il se sert chez elles avant de toucher au jeu. Tout est annulé à la fin.
static class Lightener
{
    const uint SetInfo = 0x0200, SetQuota = 0x0100, VeryLow = 1;
    static string FilePath => Path.Combine(Settings.Dir, "allegees.txt");

    /// `untilGameEnds` : baisse aussi leur priorité mémoire, et note l'ancienne pour la rendre.
    public static int Lighten(List<Proc> procs, bool untilGameEnds)
    {
        var undo = new List<string>(); var done = 0;
        foreach (var p in procs)
        {
            var h = Open(p.Pid, p.Start, SetQuota);
            if (h == 0) continue;
            if (untilGameEnds && Native.MemoryPriority(h) is uint old && old > VeryLow) undo.Add(FormattableString.Invariant($"{p.Pid} {p.Start} {old}"));
            Native.CloseHandle(h);
        }
        if (undo.Count > 0)
            try { Directory.CreateDirectory(Settings.Dir); File.AppendAllLines(FilePath, undo); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; } // sans trace, pas de retour arrière : on s'abstient
        foreach (var p in procs)
        {
            var h = Open(p.Pid, p.Start, SetQuota);
            if (h == 0) continue;
            if (untilGameEnds) Native.SetMemoryPriority(h, VeryLow);
            if (Native.EmptyWorkingSet(h)) done++;
            Native.CloseHandle(h);
        }
        return done;
    }

    public static void Restore()
    {
        if (!File.Exists(FilePath)) return;
        try
        {
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var a = line.Split(' ');
                if (a.Length != 3 || !int.TryParse(a[0], out var pid) || !long.TryParse(a[1], NumberStyles.None, CultureInfo.InvariantCulture, out var start) || !uint.TryParse(a[2], out var old)) continue;
                var h = Open(pid, start, 0);
                if (h == 0) continue;
                Native.SetMemoryPriority(h, old);
                Native.CloseHandle(h);
            }
            File.Delete(FilePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static nint Open(int pid, long start, uint extra)
    {
        var h = Native.OpenProcess(Native.QueryLimited | SetInfo | extra, false, (uint)pid);
        if (h != 0 && Native.StartOf(h) != start) { Native.CloseHandle(h); return 0; }
        return h;
    }
}
