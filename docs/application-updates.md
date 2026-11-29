# Installation et mises à jour par CyInstaller

CyEngineHub utilise le moteur CyInstaller 0.1.0 publié au commit `410d520`, installé dans `_cyinstall/` à la racine de l’application ou de sa copie portable. Le manifeste conserve `app.id: mrmybal.cyenginehub` et le dépôt public `MrMybal/CyEngineHub`. Il déclare explicitement `"signing": {"mode": "github"}` : HTTPS et SHA-256, sans signature Ed25519, clé privée ni vérificateur externe. Les recherches, la sélection stable/bêta, les téléchargements, le remplacement et le retour arrière sont exclusivement gérés par ce moteur.

Dans **Paramètres → Avancé → Mises à jour**, la source est affichée en lecture seule. Le choix de canal et la recherche au lancement restent configurables. Les anciens réglages correspondants sont transmis une seule fois à `config`, après reconnaissance d’une installation gérée ; les réglages faits ensuite dans CyInstaller sont conservés. L’ancien dépôt personnalisé reste dans la base pour mémoire mais ne remplace pas la source de confiance du manifeste.

La recherche automatique utilise `check --auto`, en arrière-plan. La demande manuelle utilise `check` sans `--auto`. Un résultat hors ligne ou en cache est signalé comme tel ; une erreur ne signifie jamais « à jour ». Il n’existe aucun repli sur l’ancien updater. Une build de développement est explicitement marquée et ne lance pas de recherche automatique.

**Ouvrir CyInstaller** lance la fenêtre installée avec `update ui --wait-pid <PID> --relaunch`. **Plus tard** laisse le hub utilisable. Après acceptation, CyInstaller demande sa fermeture normale ; le hub ferme ses services, enregistre les réglages et termine ses tâches avant de quitter. Le moteur attend la fin du processus puis applique et relance avec `--cy-updated-from`.

Sous Windows, l’interface CyInstaller se relaie depuis un dossier temporaire pour pouvoir remplacer son moteur installé. Le runner suit le processus enfant direct, de même nom et d’empreinte identique : la fin du lanceur ne désactive donc pas prématurément la fermeture pour mise à jour. Les autres copies ne sont pas sélectionnées. Après un retour arrière, la version abandonnée est ignorée automatiquement ; le manuel décrit comment la réautoriser explicitement.

Au démarrage, `startup` précède l’initialisation des données. Un code 103 ouvre le relais de retour arrière puis ferme normalement le hub. `confirm` est appelé seulement après initialisation réussie. Une installation absente ou endommagée propose setup/réparation et conserve l’accès au hub ; elle ne fabrique aucun reçu.

## Première migration depuis Inno ou une copie portable

1. Quittez complètement l’ancien hub depuis le tray, ainsi que ses outils. Gardez l’ancien setup et sauvegardez le profil hors des deux dossiers d’installation. Les anciens profils sont dans `%LOCALAPPDATA%/CyEngineHub` ou `%LOCALAPPDATA%/CyUEHub` ; une copie portable utilise son dossier `Data`.
2. La destination personnelle par défaut reste dans `%LOCALAPPDATA%/Programs` et porte le vrai nom **CyEngineHub**. `install.allow_custom_dir: true` permet un autre dossier choisi par l’utilisateur, sous réserve des permissions ; Program Files n’est pas imposé. Si la cible normale contient l’ancienne installation Inno, sauvegardez les données utiles puis utilisez son désinstalleur vérifié avant de lancer le setup CyInstaller de confiance. Vérifiez que la cible est disponible sans supprimer de fichiers utilisateur non identifiés. Une première installation refuse une destination non vide avant toute action ancienne ; n’ajoutez pas un suffixe pour contourner ce contrôle.
Les nouveaux raccourcis et le nom affiché dans la désinstallation sont **CyEngineHub**. L’identifiant d’enregistrement reste `mrmybal.cyenginehub`. Terminez le retrait de l’ancien Inno avant de créer ses raccourcis de remplacement.

3. Les profils personnels restent à leurs emplacements actuels, sans déplacement par le setup. Les projets, moteurs et bibliothèques restent hors du payload. Pour rester portable, extrayez séparément le nouveau `*-portable.zip` complet puis transférez explicitement l’ancien `Data`, les deux copies fermées et le nouveau profil encore vide ; ne fusionnez pas arbitrairement deux bases SQLite. Une ancienne copie portable ne nécessite pas une installation classique.
4. Vérifiez les réglages, le chat, les catalogues et les projets dans la nouvelle installation. Si le lancement Windows était activé, réenregistrez-le depuis le nouveau hub afin de remplacer le chemin de l’ancienne copie. Gardez la sauvegarde jusqu’à validation. Si l’ancien programme occupe un autre emplacement, vérifiez les effets de son désinstalleur avant de le retirer pour qu’il ne supprime ni les données partagées ni les nouveaux raccourcis. Aucun nettoyage ancien destructif n’est exécuté automatiquement.
5. Une installation déjà gérée se met à jour avec son moteur si sa politique de confiance est compatible. Si son reçu manque, utilisez `repair --dir` ; cela ne convertit pas une ancienne installation Inno.

Les versions publiques jusqu’à alpha.47 utilisent Inno et n’ont pas adopté de politique CyInstaller. Les anciens builds locaux Ed25519 ou racine refusent une mise à jour ordinaire vers GitHub : obtenez le nouveau setup ou portable par un canal de confiance, choisissez un dossier distinct et conservez l’ancienne copie et ses données jusqu’à validation. Ne modifiez pas les reçus ou la politique installée pour contourner ce refus.

<a id="installation-directory"></a>

## Installations existantes et changement volontaire de dossier

La correction de paquetage alpha.48 garde les binaires applicatifs validés, la version, l’identité, le périmètre personnel, la confiance GitHub et les chemins de données. Le nouveau défaut ne déplace pas les copies déjà installées, y compris celles dans un ancien dossier suffixé. Continuez à utiliser le moteur de leur propre `_cyinstall/` ; une recherche de mise à jour de la même version peut légitimement répondre « à jour ».

Pour changer volontairement de dossier : quittez le hub et ses outils, sauvegardez le profil et les fichiers utilisateur hors des racines du programme, conservez le setup de confiance, puis utilisez le désinstalleur de la copie installée avec conservation de configuration et données. Depuis son dossier, la commande est `./_cyinstall/cyinstall.exe uninstall --clean --keep config,data --app mrmybal.cyenginehub`. Vérifiez la désinstallation et la disponibilité de la destination avant d’y installer le paquet corrigé. Les profils externes restent à leurs emplacements déclarés. Contrôlez réglages/projets et réenregistrez le lancement Windows si nécessaire avant de retirer la sauvegarde. Ne renommez pas manuellement les dossiers et ne réécrivez ni reçu ni registre. Le déplacement d’une copie portable complète reste une opération distincte.

## Copies portables autonomes

Le ZIP `*-portable.zip` destiné à l’utilisateur inclut son moteur, `CyInstallerUpdate.exe`, `_cyinstall/portable.json` et un reçu relatif `install_dir: "."`, créés par CyInstaller. Le hub utilise le dossier local historique `Data`, sans exiger `portable.flag`. Le manifeste préserve `Data` et `portable.flag`, avec cache et journaux dans `Data/Cache` et `Data/Logs`. Les liens/jonctions de données portables sont refusés.

Après déplacement, l’adaptateur résout les métadonnées depuis la racine de l’exécutable et utilise exclusivement son moteur local ; une autre copie ou installation n’est pas sélectionnée. Publiez également `*-portable-payload.zip`, réservé à l’updater. Une copie portable endommagée demande une archive connue, sans fabriquer de reçu ni utiliser la réparation d’une autre installation.

La désinstallation CyInstaller laisse les données externes par défaut. Pour une désinstallation complète avec conservation du profil, utilisez `uninstall --clean --keep config,data`. Conservez les sauvegardes jusqu’à vérification. L’ancien désinstalleur Inno ne doit pas cibler la nouvelle destination.

## Construction et release locale

Le contrat Windows x64 est dans `.cyinstaller/cyinstaller.json`. L’application est autonome .NET, son pont natif utilise un runtime C statique ; WebView2 est un prérequis optionnel pour les connexions intégrées aux marketplaces. Les notices moteur sont sous `LICENCES/CyInstaller`. La révision et les empreintes du moteur local audité sont dans `.cyinstaller/engine.lock.json`.

Le mode GitHub ne génère aucune clé, ne passe jamais `--key` et ne lance aucun workflow de signature. Vérifiez l’archive téléchargée contre son digest GitHub et le fichier SHA256SUMS publié avant extraction/exécution ; les empreintes CLI/UI verrouillées sont contrôlées par le script de paquetage. Aucun jeton GitHub n’est embarqué.

```powershell
./tools/release/build-windows.ps1 -NativeAdapterRoot <adaptateurs-compilés-et-audités> -OutputRoot <nouveau-dossier-artifacts>
# Release suivante : ajouter -PreviousUpdateManifest <release-précédente/update.json>
```

Le script compile le payload complet, contrôle sa confidentialité et confie à `release` la création du ZIP applicatif, du setup hors ligne, du websetup, des archives/payloads portables, du moteur, du manifeste, de `update.json` et des sommes SHA-256. Il n’embarque ni ancien helper ni `_cyinstall` fabriqué à la main. Le script Inno historique est remplacé dans le parcours actif ; ses sources restent disponibles dans Git.

Publiez l’ensemble des assets dans une release du dépôt de distribution `MrMybal/CyEngineHub`, lisible sans authentification, avec un tag et une section CHANGELOG correspondant à la version du binaire. Les paquets utilisent GitHub/HTTPS et SHA-256 ; ils n’annoncent aucune signature cryptographique absente. Authenticode est une protection distincte et n’est pas fourni. Le websetup nécessite les assets effectivement publiés.

La seule cible distribuée de CyEngineHub reste Windows 10/11 x64 : une cible Linux du moteur CyInstaller ne crée pas une édition Linux de l’application. Avant push/tag/publication, examiner les déclencheurs, employer `[skip ci]` et désactiver temporairement les seuls workflows concernés si nécessaire, puis restaurer leur état initial. Tout est compilé et testé localement.

## Validation

Sous Windows, le hub protège ses fenêtres techniques cachées contre le `WM_CLOSE` global du moteur 0.1.0 pendant une mise à jour. La fenêtre principale reçoit toujours sa fermeture normale ; les réglages et les services sont nettoyés avant l’arrêt. Le filtre reste dans le thread UI du hub et ne contrôle aucune autre application. La détection des processus du manifeste est limitée au dossier de cette copie, sans noms globaux qui pourraient fermer les outils d’une autre installation.

`dotnet test tests/CyEngineHub.Updates.Tests -c Release` contrôle le protocole, les erreurs, les chemins installés, le relais 103, la concurrence et la confirmation saine. Le scénario `UsabilitySmoke --app-updates-only` couvre les commandes réelles de l’interface et la conservation des préférences. Les essais d’installation/mise à jour doivent utiliser `CYI_SANDBOX` et une source locale de releases, sans toucher aux installations personnelles. Le passage en production exige la publication effective d’une première release gérée puis d’une suivante, et la validation du canal en ligne.
