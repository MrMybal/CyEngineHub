---
id: app-updates
title: Mettre à jour CyEngineHub
description: Installer et mettre à jour le hub avec CyInstaller.
section: Réglages et maintenance
parent: settings
order: 22
sourceRevision: 7
kind: guide
previous: storage
next: troubleshooting
---
# Mettre à jour CyEngineHub {#update-cyenginehub-itself}

CyEngineHub confie ses mises à jour au moteur CyInstaller installé avec l’application. Dans **Paramètres → Avancé → Mises à jour**, consultez la source de distribution, choisissez le canal stable ou Alpha/Bêta et activez ou désactivez la recherche au lancement. Cette release utilise explicitement le mode GitHub : dépôt public configuré, HTTPS et SHA-256, sans signature de release Ed25519 ni clé de signature.

## Vérifier et décider {#check-and-decide}

Les recherches s’exécutent en arrière-plan. La recherche automatique respecte l’intervalle configuré ; **Vérifier maintenant** demande une recherche explicite. Une erreur réseau ou d’intégrité ne signifie jamais « à jour ». Les résultats en cache ou hors ligne sont signalés.

Le hub affiche les notes choisies par CyInstaller. **Plus tard** ou Échap ferme la proposition sans télécharger. **Ouvrir CyInstaller** ouvre la fenêtre du moteur ; choisir **Plus tard** dans cette fenêtre permet aussi de continuer à utiliser le hub. En acceptant la mise à jour, vous autorisez le moteur à vérifier, télécharger et installer la version proposée.

Enregistrez votre travail et terminez les tâches importantes. Après acceptation, le moteur demande une fermeture normale ; le hub termine ses services et ses tâches, puis le moteur attend la fin du processus, applique les fichiers et relance l’application. Il ne force pas la perte de travail. Une installation qui fonctionne confirme son démarrage. Si plusieurs lancements échouent avant confirmation, CyInstaller peut proposer le retour à la version précédente.

```diagram
{"type":"flow","title":"Mise à jour de l’application avec CyInstaller","nodes":[{"id":"step-0","label":"CyInstaller recherche la release du canal choisi","x":20,"y":20,"width":560},{"id":"step-1","label":"Choisir Ouvrir CyInstaller puis accepter","x":20,"y":130,"width":560},{"id":"step-2","label":"Le moteur contrôle SHA-256 et télécharge le payload","x":20,"y":240,"width":560},{"id":"step-3","label":"Le hub ferme normalement ; le moteur applique la mise à jour","x":20,"y":350,"width":560},{"id":"step-4","label":"Relance et confirmation saine, ou proposition de retour arrière","x":20,"y":460,"width":560}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"}],"description":"Acceptez dans CyInstaller, laissez le hub se fermer normalement puis vérifiez l’installation relancée. Les patchs moteur suivent un autre parcours."}
```

## Réessayer après un retour arrière {#retry-after-rollback}

Après un retour arrière, CyInstaller ignore automatiquement la version abandonnée. Le statut `skipped` signifie qu'elle est volontairement exclue des propositions. Pour la réessayer, réinitialisez explicitement les versions ignorées. Cette commande avancée efface toute la liste pour la copie sélectionnée ; exécutez-la depuis le dossier de cette application dans Windows PowerShell :

```powershell
.\_cyinstall\cyinstall.exe --% config set skipped_versions "" --app mrmybal.cyenginehub
```

Relancez ensuite **Vérifier maintenant**.

## Première installation ou réparation {#missing-proposal-or-unavailable-installation}

Une ancienne installation Inno nécessite d’abord un setup CyInstaller de confiance. Quittez l’ancienne copie et sauvegardez son profil hors du dossier du programme. Le dossier personnel proposé est `%LOCALAPPDATA%/Programs/CyEngineHub`. Vous pouvez choisir un autre emplacement accessible en écriture ; Program Files n’est pas imposé. Si la cible normale contient l’ancienne installation, utilisez son désinstalleur vérifié et contrôlez sa disponibilité avant le setup. Un dossier non vide est refusé ; n’ajoutez pas un suffixe d’installateur pour contourner ce contrôle.

Les profils personnels restent dans leurs emplacements existants. Les moteurs, projets et bibliothèques ne font pas partie du payload remplacé. Pour une ancienne copie portable, sauvegardez son dossier **Data** et évitez de fusionner deux bases de données. Gardez la sauvegarde jusqu’à validation de la nouvelle installation. Si une ancienne installation reste ailleurs, contrôlez son désinstalleur avant de la retirer pour préserver les données partagées et les raccourcis de remplacement. Si le démarrage Windows était actif, réenregistrez-le depuis le nouveau hub.

Une installation endommagée demande setup ou réparation, sans relancer l’ancien updater. Une build de développement désactive explicitement la recherche automatique. Le setup hors ligne fonctionne avec son payload intégré ; le websetup et les mises à jour en ligne demandent une release effectivement publiée et accessible sans authentification GitHub. Construire des fichiers ne les publie pas.

Voir aussi [les patchs moteur](doc:engine-updates) et [le dépannage](doc:troubleshooting).

## Dossiers des installations existantes {#installation-directory}

Les paquets alpha.48 corrigés gardent la version applicative et les binaires validés. Le nouveau défaut ne déplace aucune installation existante. Une copie déjà installée dans `CyEngineHub-CyInstaller` conserve cet emplacement et son propre moteur `_cyinstall/`. La mettre à jour ou la réparer ne demande pas son déplacement.

Pour changer volontairement l’emplacement d’une copie installée, fermez le hub et ses outils, sauvegardez le profil et les fichiers utilisateur hors des deux dossiers du programme, et conservez le setup de confiance. Utilisez le désinstalleur CyInstaller de cette copie en **conservant configuration et données**. Depuis son dossier d’installation, l’équivalent CLI est :

```powershell
.\_cyinstall\cyinstall.exe uninstall --clean --keep config,data --app mrmybal.cyenginehub
```

Vérifiez que l’ancienne installation gérée a été retirée et que la cible souhaitée est disponible, puis lancez le setup corrigé et choisissez le nouvel emplacement. Les chemins du profil externe restent identiques. Vérifiez réglages et projets, puis réenregistrez le lancement Windows s’il est activé. Gardez la sauvegarde jusqu’à validation. Ne renommez jamais un dossier installé dans l’Explorateur et ne modifiez pas les reçus ou chemins du registre. Les copies portables gardent leur [déplacement de dossier pris en charge](doc:app-updates#portable-updates), distinct de cette procédure.

## Mises à jour portables autonomes {#portable-updates}

Extrayez le `*-portable.zip` complet puis lancez `CyEngineHub.Desktop.exe`. Son updater et `_cyinstall/` restent avec cette copie ; `Data` conserve réglages, catalogues, cache et journaux. Mise à jour et retour arrière préservent ce dossier après déplacement, sans modifier une autre copie portable ou une installation distincte. `CyInstallerUpdate.exe` ouvre aussi l’updater de cette copie. Le `*-portable-payload.zip` sert à l’updater, pas à l’extraction initiale.

Depuis une ancienne copie portable, fermez les deux copies, sauvegardez son `Data` hors de leurs dossiers puis transférez-le explicitement vers une nouvelle archive extraite séparément dont le profil est encore vide. Ne fusionnez pas deux bases SQLite indépendantes. L’ancien `portable.flag` reste pris en charge.

## Anciens builds locaux signés {#verification-mode}

Les releases publiques jusqu’à alpha.47 utilisaient Inno. Une copie locale CyInstaller ayant adopté Ed25519 ou une autorité racine refuse une mise à jour ordinaire vers le mode GitHub. Obtenez le nouveau setup ou portable complet par le canal de release de confiance et migrez vers un dossier distinct en gardant l’ancienne copie et ses données. Ne modifiez pas les métadonnées de confiance pour contourner ce refus. HTTPS et les empreintes attestent de la distribution par le dépôt et de l’intégrité des fichiers, pas d’une signature indépendante de l’éditeur.
