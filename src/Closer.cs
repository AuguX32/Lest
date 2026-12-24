namespace Lest;

public enum Outcome { Closed, WaitingForUser, Refused }
public sealed record CloseResult(AppGroup App, Outcome Outcome, long Freed);

public static class Closer
{
    const uint WmClose = 0x0010;

    public static async Task<List<CloseResult>> CloseAll(IEnumerable<AppGroup> apps) =>
        (await Task.WhenAll(apps.Select(a => Task.Run(() => Close(a))))).ToList();

    static async Task<CloseResult> Close(AppGroup app)
    {
        var alive = app.Procs.Where(IsSame).ToList();
        if (HasWindows(alive))
        {
            // Fermeture polie, comme un clic sur la croix : l'appli peut proposer d'enregistrer.
            var map = Native.UserWindows();
            foreach (var h in alive.Where(p => map.ContainsKey(p.Pid)).SelectMany(p => map[p.Pid])) Native.PostMessageW(h, WmClose, 0, 0);
            for (var i = 0; i < 32 && HasWindows(alive); i++) await Task.Delay(250);
            if (HasWindows(alive)) return new(app, Outcome.WaitingForUser, 0); // jamais forcée : travail peut-être non enregistré
            for (var i = 0; i < 12 && alive.Any(IsSame); i++) await Task.Delay(250);
        }
        foreach (var p in alive.OrderBy(p => p.Start)) Kill(p);
        var left = alive.Where(IsSame).ToList();
        var freed = alive.Except(left).Sum(p => p.Memory);
        return new(app, left.Count == 0 ? Outcome.Closed : Outcome.Refused, freed);
    }

    static bool HasWindows(List<Proc> procs)
    {
        var map = Native.UserWindows();
        return procs.Any(p => map.ContainsKey(p.Pid) && IsSame(p));
    }

    /// Windows réutilise les numéros de processus : l'heure de démarrage confirme que c'est bien le même.
    static bool IsSame(Proc p)
    {
        var h = Native.OpenProcess(Native.QueryLimited | Native.Synchronize, false, (uint)p.Pid);
        if (h == 0) h = Native.OpenProcess(Native.QueryLimited, false, (uint)p.Pid);
        if (h == 0) return false;
        try { return Native.StartOf(h) == p.Start && Native.WaitForSingleObject(h, 0) != 0; }
        finally { Native.CloseHandle(h); }
    }

    static void Kill(Proc p)
    {
        var h = Native.OpenProcess(Native.QueryLimited | Native.Terminate | Native.Synchronize, false, (uint)p.Pid);
        if (h == 0) return;
        try
        {
            if (Native.StartOf(h) != p.Start) return;
            if (Native.TerminateProcess(h, 0)) Native.WaitForSingleObject(h, 3000);
        }
        finally { Native.CloseHandle(h); }
    }
}
