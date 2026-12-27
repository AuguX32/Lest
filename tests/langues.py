"""Contrôle statique des textes : python tests/langues.py [dossier des sources 3.0.0]"""
import glob, hashlib, os, re, sys, unicodedata
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); src = root + '/src'
bad = []; n = 0
def check(ok, *what):
    global n; n += 1
    if not ok: bad.append(' '.join(map(str, what)))
def read(c):
    d = {}; order = []
    raw = open(f'{src}/langues/{c}.txt', 'rb').read(); check(not raw.startswith(b'\xef\xbb\xbf'), c, 'BOM')
    for l in raw.decode('utf-8').splitlines():
        if l.startswith('#'): continue
        k, sep, v = l.partition(' = '); check(sep, c, 'ligne invalide', l); check(k not in d, c, 'doublon', k); d[k] = v; order.append(k)
    return d, order
codes = re.findall(r'"([\w-]+)"', re.search(r'Codes = \{(.*?)\}', open(src + '/Lang.cs', encoding='utf-8').read(), re.S)[1])
files = sorted(os.path.basename(f)[:-4] for f in glob.glob(src + '/langues/*.txt'))
check(sorted(codes) == files, 'liste du code / fichiers', set(codes) ^ set(files))
en, order = read('en'); fr, _ = read('fr'); all_ = {c: read(c) for c in files}
SCRIPT = {'ru': 'CYRILLIC', 'uk': 'CYRILLIC', 'bg': 'CYRILLIC', 'el': 'GREEK', 'ar': 'ARABIC', 'fa': 'ARABIC', 'he': 'HEBREW', 'hi': 'DEVANAGARI', 'th': 'THAI', 'ko': 'HANGUL', 'ja': 'CJK|HIRAGANA|KATAKANA', 'zh-Hans': 'CJK', 'zh-Hant': 'CJK'}
FORBID = {'ru': 'іїєґ', 'uk': 'ыэёъ', 'bg': 'ыэёіїє', 'zh-Hans': '應關閉開啟遊戲記憶體釋設視圖後這會與時鐘說語請選擇檔點擊為', 'zh-Hant': '应关闭开启游戏记忆体释设视图标后这会与时钟说语请选择档点击为', 'fa': 'يك', 'pt-PT': '\u200b', 'ro': 'şţŞŢ'}
SAME = {'look.katana', 'look.monogram', 'look.memory', 'unit.mb', 'unit.gb', 'tab.apps', 'apps.total', 'tab.boot', 'apps.free', 'look.icon', 'legend.free'}
BRANDS = r'Lest\.exe|Lest|Windows\w*|Steam\w*|Store\w*|\{\d\}|MB|GB|MiB|Mt|Gt'
for c, (d, o) in all_.items():
    check(o == order, c, 'clés différentes :', set(o) ^ set(order))
    if o != order: continue
    for k, v in d.items():
        w = f'{c} {k}'
        check(v and v == v.strip(), w, 'vide ou espaces'); check(unicodedata.is_normalized('NFC', v), w, 'non NFC')
        check(sorted(set(re.findall(r'\{\d\}', v))) == sorted(set(re.findall(r'\{\d\}', en[k]))), w, 'paramètres', v)
        check(not re.search(r'[{}]', re.sub(r'\{\d\}', '', v)), w, 'accolade isolée')
        check(not [x for x in v if unicodedata.category(x) in ('Cc', 'Co', 'Cn') or x == '\ufffd' or unicodedata.category(x) == 'Cf' and x not in '\u200f\u200c'], w, 'caractère interdit')
        check(not set(v) & set(FORBID.get(c, '')), w, 'lettre étrangère à la langue', set(v) & set(FORBID.get(c, '')))
        text = re.sub(BRANDS, '', v)
        letters = [x for x in text if x.isalpha()]
        want = SCRIPT.get(c, 'LATIN'); alien = [x for x in letters if not re.search(want, unicodedata.name(x, ''))]
        check(not alien, w, 'autre écriture', ''.join(alien), '|', v)
        if c not in ('en', 'fr') and k not in SAME: check(v not in (en[k], fr[k]), w, 'non traduit ?', v)
    check(o[:4] == ['tray.tip', 'tray.open', 'tray.release', 'tray.quit'], c, 'tray en tête'); check(len(d['tray.tip']) <= 127, c, 'infobulle du tray trop longue')
    check(len({d['verdict.keep'], d['verdict.ask'], d['verdict.close']}) == 3, c, 'Garder/Demander/Fermer se confondent'); check(len({d['legend.keep'], d['legend.ask'], d['legend.close'], d['legend.system'], d['legend.free']}) == 5, c, 'légendes ambiguës')
    check(len({d['prompt.keep'], d['prompt.close'], d['prompt.closing']}) == 3, c, 'boutons ambigus'); check(len({d['result.none'], d['result.nothing'], d['toast.closed']}) == 3, c, 'résultats ambigus')
    q = {'el': ';', 'ar': '؟', 'fa': '؟', 'ja': '？', 'zh-Hans': '？', 'zh-Hant': '？', 'th': 'ไหม'}.get(c, '?')
    for k in ('prompt.title', 'prompt.title.game'): check(d[k].endswith(q), c, k, 'la question doit rester une question', d[k])
# Clés utilisées = clés définies ; aucun texte visible écrit en dur
code = {f: open(f, encoding='utf-8-sig').read() for f in glob.glob(src + '/*.cs') + glob.glob(src + '/*.xaml')}
used = set(); keyre = r'"((?:tray|window|tab|apps|verdict|legend|block|status|game|result|toast|sim|prompt|reason|boot|set|lang|look|rules|unit)\.[a-z.]+)"'
for f, t in code.items():
    if os.path.basename(f).startswith('Test'): continue
    used |= set(re.findall(keyre, t)) | set(re.findall(r'\{l:T ([a-z.]+)\}', t))
    if f.endswith('.xaml'):
        for a, v in re.findall(r'\b(Text|Content|ToolTip|Title|AutomationProperties\.Name)="([^"{&]+)"', t): check(v == 'Lest', os.path.basename(f), 'texte en dur', a, v)
    else:
        for l in t.splitlines():
            l = re.sub(r'\s*//.*$', '', l)
            for v in re.findall(r'"((?:[^"\\]|\\.)*)"', l):
                if re.search(r'[À-ÿ]', v): check(v in ('Système', 'Sécurité', 'Lancé par Steam', 'libération', 'aperçu', 'Mobile connecté') or os.path.basename(f) == 'LangUi.cs', os.path.basename(f), 'texte en dur', v)
used -= {'tray.', 'tray.txt'}; check(used == set(order), 'clés utilisées / définies', used ^ set(order))
if len(sys.argv) > 1:
    h = lambda p: hashlib.sha256(open(p, 'rb').read()).hexdigest(); a = sorted(glob.glob(sys.argv[1] + '/assets/**/*.*', recursive=True))
    for p in a: check(h(p) == h(src + p[len(sys.argv[1]):]), 'asset modifié', p)
    print(f'assets identiques à 3.0.0 : {len(a)} fichiers comparés')
print(f'{len(files)} langues, {len(order)} textes chacune, {n} contrôles, {len(bad)} échec(s)'); print('\n'.join(bad[:80])); sys.exit(bool(bad))
