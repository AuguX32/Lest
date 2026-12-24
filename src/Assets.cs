using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Lest;

/// Les trois icônes. Sans WPF, car le veilleur s'en sert aussi.
public static class IconChoice
{
    public static readonly string[] All = { "Katana", "Lift", "Orion" };

    /// Lecture directe du fichier : charger le moteur JSON coûterait de la mémoire au veilleur.
    public static int Current()
    {
        try
        {
            var text = File.ReadAllText(Path.Combine(Settings.Dir, "reglages.json"));
            for (var i = 1; i < All.Length; i++) if (text.Contains($"\"Icone\": \"{All[i]}\"", StringComparison.Ordinal)) return i;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return 0;
    }

    public static Stream Open(string file) => Assembly.GetExecutingAssembly().GetManifestResourceStream(file)!;

    [DllImport("user32")] static extern nint CreateIconFromResourceEx(byte[] bits, int size, bool icon, uint version, int w, int h, uint flags);

    /// Charge la seule image utile de l'ICO : la plus petite qui couvre la taille demandée.
    public static nint Load(int choice, int size)
    {
        using var s = Open($"icone-{All[choice]}.ico");
        var head = new byte[6]; s.ReadExactly(head);
        var dir = new byte[16 * BitConverter.ToUInt16(head, 4)]; s.ReadExactly(dir);
        int best = -1, bestW = 0;
        for (var i = 0; i < dir.Length; i += 16)
        {
            var w = dir[i] == 0 ? 256 : dir[i];
            if (best < 0 || (w >= size ? bestW < size || w < bestW : w > bestW && bestW < size)) (best, bestW) = (i, w);
        }
        var data = new byte[BitConverter.ToInt32(dir, best + 8)];
        s.Position = BitConverter.ToInt32(dir, best + 12); s.ReadExactly(data);
        return CreateIconFromResourceEx(data, data.Length, true, 0x30000, size, size, 0);
    }
}
