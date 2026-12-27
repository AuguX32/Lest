# Lest 3.1 : tests exécutés le 25/12/2026

Base : Lest 3.0.0 (commit 16954f7). Compiler depuis `src` : `dotnet publish -c Release -p:PublishSingleFile=true -o ..`
La version de test ajoute `-p:DefineConstants=DEBUG` et un autre dossier de sortie. Ses crochets sont absents de l'EXE livré.
Aucun test ne ferme de vraie application : processus factices, zone isolée, faux signal Steam, réglages et démarrage Windows séparés.

## Langues : 36, toutes à 85 textes sur 85
| Relecture | Langues |
|---|---|
| Références | français (textes de 3.0.0, une consigne précisée), anglais |
| Relecture humaine conseillée | allemand, espagnol, italien, portugais (Brésil, Portugal), néerlandais, catalan, suédois, norvégien bokmål, danois, polonais, tchèque, russe, ukrainien, turc, indonésien, japonais, coréen, chinois simplifié et traditionnel |
| Relecture humaine à faire avant une large diffusion | arabe, hébreu, persan, hindi, thaï, vietnamien, malais, finnois, hongrois, grec, roumain, bulgare, croate, slovaque |

« Complète » veut dire : aucun texte manquant. Toutes les traductions ont été écrites par Claude ; aucune personne de langue maternelle ne les a relues.
À relire en priorité : `verdict.*`, `prompt.*`, `result.*` et `set.auto.text`, qui parlent de fermeture.

## Contrôle statique (`python tests/langues.py <sources 3.0.0>`)
Clés et ordre, paramètres, caractères, écriture de chaque langue, Garder/Demander/Fermer distincts, questions qui restent des questions, aucun texte en dur, assets.
```
assets identiques à 3.0.0 : 10 fichiers comparés
36 langues, 85 textes chacune, 30788 contrôles, 0 échec(s)
```
Fautes introduites exprès dans une copie (libellés confondus, clé retirée, paramètre effacé, lettre latine dans un mot russe) : les 4 sont détectées.

## Dans la vraie interface (`tests/interface.ps1`)
Détection, repli, persistance, sélecteur, sens d'affichage, puis les 36 langues à 780 et 940 px : page Applis, Démarrage, Réglages, question, résultat, notification.
```
OK    Windows fr-CA : fr
OK    Windows en-GB : en
OK    Windows de-AT : de
OK    Windows pt : pt-BR
OK    Windows pt-BR : pt-BR
OK    Windows pt-PT : pt-PT
OK    Windows pt-AO : pt-PT
OK    Windows zh-CN : zh-Hans
OK    Windows zh-Hans-HK : zh-Hans
OK    Windows zh-SG : zh-Hans
OK    Windows zh-TW : zh-Hant
OK    Windows zh-HK : zh-Hant
OK    Windows zh-Hant-MO : zh-Hant
OK    Windows nn-NO : nb
OK    Windows no : nb
OK    Windows iw : he
OK    Windows in-ID : id
OK    Windows ar-MA : ar
OK    Windows es-419 : es
OK    Windows JA-jp : ja
OK    Windows is-IS : -
OK    Windows sw : -
OK    Windows (vide) : -
OK    1er choix Windows non fourni, 2e fourni : sv
OK    aucune langue Windows fournie : en
OK    Windows ne répond rien : en
OK    choix explicite plus fort que Windows : ja
OK    choix inconnu dans le fichier : it
OK    texte manquant : Startup
OK    texte mal formé : Hades II is running.
OK    clé inconnue : rien.du.tout
OK    fichier de langue absent : 0
OK    taille fr : 12,3 Go
OK    taille en : 12.3 GB
OK    taille de : 12,3 GB
OK    taille ru : 12,3 ГБ
OK    taille ja : 12.3 GB
OK    taille ar : 12.3 غيغابايت
OK    taille fa : 12.3 گیگابایت
OK    taille fi : 12,3 Gt
OK    ordre affiché he « .NET Host » : True
OK    ordre affiché he « Notepad++ » : True
OK    ordre affiché he « 2.5 GB » : True
OK    ordre affiché ar « .NET Host » : True
OK    ordre affiché ar « Notepad++ » : True
OK    ordre affiché ar « 2.5 GB » : True
OK    ordre affiché fa « .NET Host » : True
OK    ordre affiché fa « Notepad++ » : True
OK    ordre affiché fa « 2.5 GB » : True
OK    sélecteur « ar » : ar|ar|الإعدادات|RightToLeft|True
OK      règle et réglages intacts : Démo & Cie|Close|False|Lift
OK    sélecteur « de » : de|de|Einstellungen|LeftToRight|True
OK      règle et réglages intacts : Démo & Cie|Close|False|Lift
OK    sélecteur «  » : |fr|Réglages|LeftToRight|True
OK      règle et réglages intacts : Démo & Cie|Close|False|Lift
OK    témoin : un texte coupé est bien détecté
12 langues affichées, 0 problème(s)
OK    témoin : un texte coupé est bien détecté
12 langues affichées, 0 problème(s)
OK    témoin : un texte coupé est bien détecté
12 langues affichées, 0 problème(s)
```

## Scénarios de fermeture, chacun dans une autre langue (`tests/tous-scenarios.ps1`)
```
en-US : [OK] reussite-auto | fermees: slack (attendu slack) | animations: 1 (attendu 1)
de-DE : [OK] reussite-question | fermees: slack,doute,winnormal (attendu slack,doute,winnormal) | animations: 1 (attendu 1)
      message affiche : 2 Apps geschlossen, etwa 87 MB freigegeben.
ja-JP : [OK] reussite-manuelle | fermees: slack,doute (attendu slack,doute) | animations: 1 (attendu 1)
      message affiche : 1 個のアプリを閉じ、約 42 MB を解放しました。
ar-SA : [OK] travail-non-enregistre | fermees: slack,doute (attendu slack,doute) | animations: 0 (attendu 0)
      garde pendant le jeu: priorite 1
      garde apres: priorite 5, trace effacee: True
      message affiche : أُغلق تطبيق واحد، وتحرّر نحو ‏42 ميغابايت‏. بقي مفتوحًا في انتظار ردّك: ‏‏‎winsave‎‏.
fr-FR : [OK] rien-a-fermer | fermees:  (attendu ) | animations: 0 (attendu 0)
```

## Mémoire, 3.0.0 et 3.1 mesurées ensemble (`tests/memoire.ps1`)
```
3.0.0 fr veilleur | RAM privee   1,05 Mo | en place    5,7 Mo | engagee   6,2 Mo
3.1   fr veilleur | RAM privee   1,11 Mo | en place    5,8 Mo | engagee   5,7 Mo
3.0.0 fr veilleur | RAM privee   1,06 Mo | en place    5,7 Mo | engagee   6,2 Mo
3.1   fr veilleur | RAM privee   1,07 Mo | en place    5,8 Mo | engagee   5,7 Mo
3.1   ja veilleur | RAM privee   1,11 Mo | en place    5,8 Mo | engagee   5,7 Mo
3.1   ar veilleur | RAM privee   1,08 Mo | en place    5,8 Mo | engagee   5,7 Mo
3.0.0 fr fenetre  | RAM privee  33,32 Mo | en place  103,8 Mo | engagee  38,1 Mo
3.1   fr fenetre  | RAM privee  32,62 Mo | en place  103,1 Mo | engagee  38,4 Mo
3.1   ja fenetre  | RAM privee  31,79 Mo | en place  102,8 Mo | engagee  36,7 Mo
3.1   ar fenetre  | RAM privee  30,79 Mo | en place  101,9 Mo | engagee  35,8 Mo
modules du veilleur : 39 en 3.0.0, 39 en 3.1 ; ajoutes :  ; WPF ou JSON : 0
```
La fenêtre varie de plusieurs Mo d'une mesure à l'autre ; aucun écart régulier entre les deux versions.

## EXE livré (`tests/icone.ps1`)
```
icone de l'EXE : tailles 16, 20, 24, 28, 32, 40, 48, 64, 128, 256 ; identiques au fichier : 10/10
raccourci : cible Lest.exe, icone ',0' (index 0 de l'EXE)
version : 3.1.0.0, 923 Ko
version livree, interface WPF chargee puis quittee sans jeu : termine=True code=0
```

## Captures regardées à l'œil
Anglais, allemand, japonais, arabe, hébreu, persan, hindi, vietnamien, russe, coréen. Deux défauts trouvés ainsi puis corrigés : « GB 2.5 » en hébreu et « NET Host. » en arabe et hébreu.

## Non testé
Un vrai jeu Steam, la fermeture de vraies applications, un écran à 125 % ou plus, un Windows installé dans une autre langue que le français (langue simulée),
le menu près de l'horloge à l'œil (son contenu est contrôlé, pas son rendu), un lecteur d'écran réel (seule la présence des noms est vérifiée).
La fenêtre et le veilleur de l'EXE livré n'ont pas été ouverts normalement, car cela aurait remplacé le Lest en cours : ils ont été testés sur la version de test de la même source.

# Ajout après 3.1 : simulation et libération réelle (27/12/2026)

Six textes `sim.*` ajoutés, soit 91 par langue (les nouveaux n'ont pas été relus par des personnes de langue maternelle). `python tests/langues.py` : 0 échec.
Version de test lancée sous Wine 9 (Linux), **pas sous un vrai Windows**, avec des processus factices. Variable `LEST_SIMULATION=1` en plus de celles de `tests/scenario.ps1`. Pour Wine, la copie de test lisait la mémoire occupée quand la mémoire privée n'était pas fournie.
Règles enregistrées : fermer `regleferme` et `bascule`, garder `reglegarde`, demander `regledemande`. Le test répond oui à la question sauf pour `garde`.
```
simulation : bascule,regleferme,slack | doute,garde,regledemande,winsave | reglegarde
rien ferme : True, simulation active : True
bascule gardee : regleferme,slack | doute,garde,regledemande,winsave | bascule,reglegarde
liberation : fermees regleferme,slack,doute,regledemande ; ouvertes bascule,reglegarde,garde,winsave (non enregistre),jeu
```
À refaire sous Windows : `tests/interface.ps1` et `tests/tous-scenarios.ps1`.
