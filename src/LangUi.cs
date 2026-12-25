using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace Lest;

/// Dans le XAML : `{l:T clé}`. Lu une fois au chargement ; changer de langue recrée la fenêtre.
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    readonly string _key;
    public TExtension(string key) { _key = key; }
    public override object ProvideValue(IServiceProvider provider) => Lang.T(_key);
}

public sealed record LangRow(string Code, string Name)
{
    static readonly Dictionary<string, string> Own = new()
    {
        ["ar"] = "العربية", ["bg"] = "Български", ["ca"] = "Català", ["cs"] = "Čeština", ["da"] = "Dansk", ["de"] = "Deutsch", ["el"] = "Ελληνικά", ["en"] = "English", ["es"] = "Español",
        ["fa"] = "فارسی", ["fi"] = "Suomi", ["fr"] = "Français", ["he"] = "עברית", ["hi"] = "हिन्दी", ["hr"] = "Hrvatski", ["hu"] = "Magyar", ["id"] = "Bahasa Indonesia", ["it"] = "Italiano",
        ["ja"] = "日本語", ["ko"] = "한국어", ["ms"] = "Bahasa Melayu", ["nb"] = "Norsk bokmål", ["nl"] = "Nederlands", ["pl"] = "Polski", ["pt-BR"] = "Português (Brasil)", ["pt-PT"] = "Português (Portugal)",
        ["ro"] = "Română", ["ru"] = "Русский", ["sk"] = "Slovenčina", ["sv"] = "Svenska", ["th"] = "ไทย", ["tr"] = "Türkçe", ["uk"] = "Українська", ["vi"] = "Tiếng Việt", ["zh-Hans"] = "简体中文", ["zh-Hant"] = "繁體中文"
    };

    /// Chaque langue sous son propre nom : on retrouve la sienne même si l'affichage est illisible.
    public static List<LangRow> All() => Lang.Codes.Select(c => new LangRow(c, Own[c])).OrderBy(r => r.Name, StringComparer.InvariantCulture).Prepend(new("", Lang.T("lang.auto"))).ToList();
    public override string ToString() => Name; // lu par les lecteurs d'écran
}

public static class LangLook
{
    /// Polices de Windows pour l'écriture affichée : aucune n'est embarquée.
    static string Script => Lang.Code switch
    {
        "ja" => ", Yu Gothic UI", "ko" => ", Malgun Gothic", "zh-Hans" => ", Microsoft YaHei UI", "zh-Hant" => ", Microsoft JhengHei UI",
        "th" => ", Leelawadee UI", "hi" => ", Nirmala UI", _ => ""
    };
    public static string Body => "Segoe UI Variable Text, Segoe UI" + Script;
    public static string Sign => (Lang.Code == "vi" ? "Segoe UI Variable Display" : "Bahnschrift") + Script + ", Segoe UI";

    public static void Apply(ResourceDictionary r)
    {
        r["Body"] = new FontFamily(Body); r["Sign"] = new FontFamily(Sign);
        r["Flow"] = Lang.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        r["Tongue"] = XmlLanguage.GetLanguage(Lang.Culture.Name);
    }
}
