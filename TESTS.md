# Lest 3 : tests exécutés le 24/12/2026

Compiler : `dotnet publish -c Release -p:PublishSingleFile=true -o ..` depuis `src`.
Les scénarios utilisent la même source compilée avec `-p:DefineConstants=DEBUG` (crochets de test, absents de la version livrée).
Ils ne ferment que des processus factices, dans une zone isolée, avec un faux signal Steam.

## Scénarios (tests/scenario.ps1)
```
[OK] reussite-auto | fermees: slack (attendu slack) | animations: 1 (attendu 1)
[OK] reussite-manuelle | fermees: slack,doute (attendu slack,doute) | animations: 1 (attendu 1)
[OK] reussite-question | fermees: slack,doute,winnormal (attendu slack,doute,winnormal) | animations: 1 (attendu 1)
[OK] rien-a-fermer | fermees:  (attendu ) | animations: 0 (attendu 0)
[OK] travail-non-enregistre | fermees: slack,doute (attendu slack,doute) | animations: 0 (attendu 0)
      garde pendant le jeu: priorite 1
      garde apres: priorite 5, trace effacee: True
```

## Règle « libération réussie »
```
OK    rien -> animation non
OK    fermee -> animation oui
OK    deja partie, 0 octet -> animation non
OK    en attente -> animation non
OK    refusee -> animation non
```

## Variantes d'icône : fenêtre (choix enregistré, relu par le veilleur), puis zone de l'horloge
```
Lift Lift
Orion Orion
Katana Katana
Orion Orion
Katana 16px ok
Lift 16px ok
Orion 16px ok
Katana 16px ok
Orion 16px ok
```

## Icône de l'EXE et démarrage de la version livrée (tests/icone.ps1)
```
icone de l'EXE : tailles 16, 20, 24, 28, 32, 40, 48, 64, 128, 256 ; identiques au fichier : 10/10
raccourci : cible Lest.exe, icone ',0' (index 0 de l'EXE)
version : 3.0.0.0, 747 Ko
version livree, interface WPF chargee puis quittee sans jeu : termine=True code=0
```

## Mémoire, Lest 2 et Lest 3 mesurés ensemble (tests/memoire.ps1)
```
V2 discret    RAM privee     1 Mo | en place 5,4 Mo | engagee 5,6 Mo
V2 fenetre    RAM privee  27,6 Mo | en place 99,0 Mo | engagee 32,9 Mo
V3 discret    RAM privee   1,1 Mo | en place 5,7 Mo | engagee 5,7 Mo
V3 fenetre    RAM privee  33,3 Mo | en place 104,4 Mo | engagee 38,2 Mo
modules WPF dans le veilleur V3 : 1 (sur 39 modules)
```
Le module compté est WindowsCodecs.dll (décodeur PNG de Windows), déjà présent dans Lest 2. Aucun module WPF.

## Non testé
Un vrai jeu Steam, la fermeture de vraies applications, le plein écran exclusif, un écran à 125 % ou plus
(les tailles 20 à 32 px ont été vérifiées sur image seulement).
