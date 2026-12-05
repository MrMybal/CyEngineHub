<table width="100%">
  <tr>
    <td width="300" align="left" valign="top">
      <a href="https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/welcome">Documentation</a><br>
      <a href="https://mrmybal.github.io/CyEngineHub/showcase/?lang=fr">Présentation</a><br>
      <a href="https://github.com/MrMybal/CyEngineHub">Dépôt des sources</a><br>
      <a href="https://github.com/MrMybal/CyEngineHub/issues">Suivi des problèmes</a><br><br>
      <sub>README</sub><br>
      <a href="README.md">English</a> · <a href="README.fr.md">Français</a>
    </td>
    <td width="400" align="center" valign="middle">
      <img src="assets/branding/cyenginehub-logo.png" alt="Logo de CyEngineHub" width="128">
    </td>
    <td width="300" align="right" valign="top">
      <p><sub>Licence de l’application</sub><br><a href="LICENSE"><strong>GPL-3.0-only</strong></a></p>
      <p><sub>Version</sub><br><a href="docs/releases/v2.0.0-alpha.49.md"><strong>2.0.0-alpha.49</strong></a><br><strong>ALPHA</strong></p>
      <p><a href="https://github.com/MrMybal/CyEngineHub/releases/download/v2.0.0-alpha.49/CyEngineHub-2.0.0-alpha.49-win-x64-setup.exe"><strong>Télécharger</strong></a><br><sub>Windows 10/11 x64</sub></p>
    </td>
  </tr>
</table>

<h1 align="center">CyEngineHub</h1>

Un hub de développement local pour gérer moteurs de jeu, projets et bibliothèques d’assets sous Windows. Unreal Engine bénéficie de l’intégration la plus poussée ; Unity, Godot et CRYENGINE disposent aussi de providers locaux. Organisez vos installations, préparez vos projets et installez les assets auxquels vous avez droit depuis une seule application.

> **ALPHA · 2.0.0-alpha.49**
>
> Cette Alpha intègre CyMCPSDK 0.8.0 avec Code Mode embarqué et documentation à la demande activés par défaut, découverte des catégories et grep natif paginé. Les permissions MCP et les mises à jour CyInstaller existantes sont conservées. [Notes de version et migration](docs/releases/v2.0.0-alpha.49.md)

[![Catalogue des moteurs CyEngineHub avec trois installations Unreal fictives](docs/screenshots/engines.png)](docs/screenshots/engines.png)

Les captures sont de véritables images non retouchées de la build de développement alpha.41, avec des données de démonstration fictives et aucun compte connecté. Elles peuvent différer de l’alpha.49. Cliquez sur une image pour l’afficher en taille réelle.

<a id="interface-officielle-v2"></a>

## À propos de CyEngineHub

Parcourez les moteurs et projets en cartes ou listes triables, recherchez et filtrez le catalogue, conservez des favoris et ouvrez une fiche au double-clic. L’interface par défaut utilise CyUI modulaire / Dear ImGui, avec thèmes et densité mémorisés ; Avalonia fournit les fenêtres natives, les surfaces graphiques et les sélecteurs de fichiers Windows. `--classic` reste un recours temporaire en cas de problème graphique.

Créez un projet Unreal Blueprint ou C++ avec un moteur identifié, un dossier de destination, un profil réutilisable, des plugins, des overrides INI et des scripts post-création. Les fiches projet donnent accès aux builds, aux diagnostics des toolchains et à la gestion des plugins. Actions suit les compilations, installations et analyses séparément de Téléchargements ; les transferts continuent pendant la navigation, avec concurrence réglable, annulation et reprise.

[![Création d’un projet Unreal avec champs nommés, sélection du moteur et sélecteur de dossier](docs/screenshots/project-creation.png)](docs/screenshots/project-creation.png)

Fab et Megascans historique Quixel proposent catalogues liés au compte, collections, téléchargements et packages locaux. Cosmos, KitBash3D/Cargo, itch.io, BlenderKit/Blendkit, ArtStation, Gumroad et CGTrader ajoutent des plugins de marketplace avec accès web officiel, enregistrement des téléchargements terminés et bibliothèques/réglages propres. Ces connecteurs n’implémentent **pas** toutes les API d’inventaire des magasins et ne remplacent pas les clients officiels Cargo/BlenderKit lorsque ceux-ci sont nécessaires.

Inspectez une variante téléchargée, sélectionnez une méthode d’installation par cible ou préparez un dérivé local distinct. Les convertisseurs de sources peuvent exporter des scènes Blender en GLB/FBX et importer les sources prises en charge avec un moteur Unreal cible. Unreal Version Bridge emploie des adaptateurs natifs correspondants, pas un simple changement d’en-tête de version. Les originaux restent distincts des dérivés ; consultez les rapports de conversion et validez le résultat dans l’éditeur cible.

[![Options de conversion de sources avec création optionnelle d’assets Unreal dans le moteur cible](docs/screenshots/source-conversion.png)](docs/screenshots/source-conversion.png)

<a id="fonctionnalités-de-cette-alpha"></a>

## Fonctionnalités

- **Moteurs** : détection, lancement, noms personnalisés, associations, informations Git, analyse de taille, téléchargements Unreal officiels et patchs explicitement confirmés. Le plan distingue transfert réseau, espace temporaire et variation de taille finale.
- **Projets** : création Blueprint/C++, profils éditables, packs de fonctionnalités, modèles de plugins, presets de build/packaging, journaux et diagnostic des prérequis.
- **Bibliothèques** : recherche, filtres, collections et groupes de packs ; compression par marketplace, quotas, bibliothèques ordonnées et emplacements séparés pour cache/téléchargements. Une installation de version locale peut réutiliser un package exploitable déjà présent.
- **Conversions** : chaînes de scripts configurables, dérivés locaux, extensions de conversion des sources et conversion expérimentale entre versions Unreal. La réparation optionnelle par agent CyMCPSDK exige un consentement distinct pour l’exécution de code.
- **Assistant et MCP.** Dans Paramètres → IA / MCP, pilotez les mêmes opérations avec le chat, le CLI JSON ou un client HTTP local. En Free, l’adresse suffit. [Configuration, commandes et autorisations](docs/ai-mcp.md)
- **Client éditeur Unreal** : un plugin Alpha optionnel, installé séparément, propose recherche dans la bibliothèque possédée, installation additive dans le projet ouvert et progression des tâches. Les ZIP précompilés sont des [fichiers de release séparés](https://github.com/MrMybal/CyEngineHub/releases/tag/v2.0.0-alpha.49) ; une compatibilité exacte avec le build moteur est nécessaire.
- **Documentation intégrée** : Aide / F1 ouvre le [lecteur HTML CyDoc 0.2.0](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/welcome) : 25 chapitres utilisateur en anglais et français, parcours guidés, recherche par section, tutoriels illustrés, références SDK publiques et schémas agrandissables dans la fenêtre.

<a id="limites-importantes"></a>

### Limites importantes

La conversion vers une ancienne version ne couvre pas universellement Blueprints, animation squelettique, World Partition ou plugins arbitraires. Un plugin exclusivement binaire ne peut pas être reciblé en changeant son libellé de version. Le bridge natif 5.7 → 5.5/5.3 possède un [périmètre validé documenté](docs/native-57-bridge-validation.md), pas une garantie pour tous les packs. Blender, les installations Unreal concernées et les autres convertisseurs externes s’installent séparément lorsqu’un parcours les nécessite.

L’accès aux marketplaces nécessite votre compte et vos droits sur les assets ; aucun connecteur ne contourne autorisations ou licences. Unity Asset Store n’a pas le même parcours distant complet que Fab. Les scripts d’installation et post-création doivent provenir de sources de confiance. Consultez les chapitres [conversion](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/conversion) et [marketplaces](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/connectors) pour les limites précises.

---

<a id="télécharger"></a>

## Installation

Les builds publiés ciblent **Windows 10/11 x64**. Le runtime .NET est inclus ; le SDK .NET sert uniquement à compiler les sources. L’hébergement du navigateur et de l’aide intégrés sous Windows utilise le runtime WebView2 de Microsoft, installé séparément. Les exécutables Alpha ne sont pas signés avec Authenticode : Windows peut afficher un avertissement.

1. [Téléchargez l’installateur Windows alpha.49](https://github.com/MrMybal/CyEngineHub/releases/download/v2.0.0-alpha.49/CyEngineHub-2.0.0-alpha.49-win-x64-setup.exe), ou choisissez le [ZIP portable complet](https://github.com/MrMybal/CyEngineHub/releases/download/v2.0.0-alpha.49/CyEngineHub-2.0.0-alpha.49-win-x64-portable.zip).
2. Lancez l’installateur par utilisateur. Il propose `%LOCALAPPDATA%/Programs/CyEngineHub` ; vous pouvez choisir un autre dossier accessible en écriture, avec élévation seulement si cet emplacement l’exige. Pour le ZIP, extrayez **tous** les fichiers ensemble avant de lancer `CyEngineHub.Desktop.exe`.
3. Ouvrez l’application, vérifiez les moteurs/projets détectés et configurez les connexions et dossiers de bibliothèque nécessaires. L’ajout d’un compte marketplace reste optionnel.

Les [fichiers et empreintes de la release](https://github.com/MrMybal/CyEngineHub/releases/tag/v2.0.0-alpha.49) comprennent `SHA256SUMS.txt`. Le plugin éditeur est une installation optionnelle distincte ; suivez son [guide d’installation et de compatibilité](docs/unreal-editor-plugin.md).

Les binaires applicatifs alpha.49 sont reconstruits avec CyMCPSDK 0.8.0. Code Mode et l’index documentaire à la demande sont activés par défaut. Les installations existantes gardent leur emplacement, y compris un ancien dossier suffixé. Ne renommez pas un dossier installé et ne modifiez pas ses reçus. Si la destination normale contient une ancienne installation Inno, sauvegardez son profil hors du dossier du programme, fermez-la et utilisez son désinstalleur vérifié avant le setup ; ne contournez pas une cible occupée par un suffixe. Voir la [procédure d’installation et de changement d’emplacement](docs/application-updates.md#installation-directory).

Le manuel complet est livré dans `Documentation/` : ouvrez directement `Documentation/Documentation.html` avec ses ressources `DocData/`, ou utilisez Aide / F1. La lecture fonctionne en `file://`, sans serveur web, CDN ni compte. L’anglais est la langue par défaut ; le français est complet et sa sélection est indépendante de l’interface applicative partiellement traduite. Commencez par le [tutoriel de première utilisation](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/welcome/first-session), puis [créez un projet](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/projects/required-choices) ou [installez un pack](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/install/review-the-installation-window). Le [guide de dépannage](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/troubleshooting/common-symptoms) associe symptômes, contrôles et résultats attendus. Les instructions IA sont livrées séparément dans `Documentation/DocAI.md`.

<a id="données-et-mises-à-jour"></a>

### Données et mises à jour

Réglages, catalogues et journaux restent dans `%LOCALAPPDATA%/CyEngineHub`. Les archives `*-portable.zip` complètes gardent leur propre dossier `Data` et leur updater, même après déplacement. Le mode historique `portable.flag` reste reconnu. Préservez les données portables pendant la migration ; l’installateur crée une installation personnelle distincte. Projets et bibliothèques restent dans leurs emplacements configurés.

Toutes les mises à jour applicatives utilisent le moteur CyInstaller de cette copie dans `_cyinstall/`. Paramètres → Avancé → Mises à jour règle les contrôles au lancement et les préversions. Le mode GitHub vérifie le dépôt public configuré par HTTPS et SHA-256, sans annoncer de signature Ed25519. Le moteur coordonne fermeture normale, remplacement, relance et confirmation du démarrage. [Migration installée/portable et limites de confiance](docs/application-updates.md). Epic/Fab propose aussi une [connexion manuelle par navigateur externe](docs/fab-login.md).

<a id="compiler-et-tester"></a>

## Sources, compilation et bibliothèques nécessaires

<details>
<summary>Compiler l’application Windows et sa documentation hors ligne</summary>

Prérequis : SDK .NET **9.0.306** (ou un correctif autorisé par `global.json`), Git, CMake 3.21+, outils C++ Visual Studio 2022/SDK Windows et Node.js **22+** avec npm pour générer la documentation. L’application cible .NET 8. L’accès aux sources CyUI/CyDoc épinglées est nécessaire ; utilisez l’authentification Git habituelle de votre machine.

```powershell
git clone https://github.com/MrMybal/CyEngineHub.git
cd CyEngineHub
dotnet restore .\CyEngineHub.sln
.\tools\ui\build-cyui-native.ps1
dotnet build .\CyEngineHub.sln -c Release
dotnet test .\CyEngineHub.sln -c Release
dotnet run --project .\src\CyEngineHub.Desktop\CyEngineHub.Desktop.csproj
```

La compilation native utilise les révisions de `native/CyEngineHub.CyUI/dependencies.lock.json`. Ne substituez pas une DLL ImGui sans rapport. La compilation du bureau génère et copie automatiquement l’export CyDoc complet ; pour le régénérer et le vérifier explicitement :

```powershell
.\.CyDocBuild\build.ps1 -Check
npm test --prefix .CyDocBuild
```

Seuls les modules image et gallery du lecteur sont sélectionnés. Les schémas SVG statiques n’exigent pas le module graph, et le lecteur n’embarque pas Three.js. Node.js et le compilateur documentaire servent à la génération, pas à la lecture du manuel installé.

Construire la présentation visuelle bilingue, avec une copie locale complète du même manuel :

```powershell
node website/build.mjs
node website/preview.mjs --port 4789 --base /showcase/
```

Ouvrez `http://127.0.0.1:4789/showcase/`, ou directement le fichier généré `dist/website/index.html`. Le [guide de compilation et de vérification du showcase](website/README.md) décrit l’usage local ; ces commandes ne publient et ne déploient rien.

Le packaging Windows utilise le moteur CyInstaller vérifié et des adaptateurs natifs correspondants contrôlés pour la confidentialité ; aucune clé de signature n’est nécessaire. `tools/release/build-windows.ps1` exécute les tests, prépare les exécutables autonomes et la documentation, contrôle le paquet et produit installateur, ZIP et empreintes ; il ne les publie pas. Voir le [guide de compilation de l’interface native](docs/cyui-migration.md) et le [parcours de publication](docs/application-updates.md). Les adaptateurs Unreal et le client éditeur ont leurs propres prérequis de compilation liés au moteur.

</details>

---

## Licence

Le code propre à CyEngineHub, les scripts intégrés et sa documentation sont sous **[GPLv3 uniquement](LICENSE)**. Le code original du [client éditeur Unreal](extensions/unreal/CyEngineHub/LICENSE) et de l’[adaptateur natif de conversion](extensions/builtin/cyenginehub.unreal-version-bridge/native-source/CyHubNativeBridge/LICENSE) est séparément sous **MIT**. Consultez le [périmètre exact des licences](LICENSING.md) ; cela ne change pas les conditions d’Unreal Engine, des assets marketplace ou des dépendances.

### Application et composants d’exécution optionnels

| Bibliothèque · sources | Licence · texte | Utilisation / périmètre |
| --- | --- | --- |
| [Avalonia 12.1.1](https://github.com/AvaloniaUI/Avalonia) | [MIT](https://licenses.nuget.org/MIT) et notices des packages | Fenêtres natives, rendu, dialogues et interface classique de secours. |
| [CyUI 1.3.0](https://github.com/MrMybal/CyUI) | [MIT](LICENCES/CyUI/LICENSE) | Modules d’interface native épinglés ; les composants Lexilla/Scintilla/SciTE conservent [leurs notices](LICENCES/CyUI/THIRD_PARTY_NOTICES.md). |
| [Dear ImGui 1.92.1](https://github.com/ocornut/imgui) / [cimgui](https://github.com/JunaMeinhold/cimgui) | [MIT](LICENCES/DearImGui/LICENSE.txt) / [MIT](LICENCES/cimgui/LICENSE) | Contrôles natifs et bridge C ABI de l’application. |
| [Hexa.NET.ImGui 2.2.8.5](https://github.com/HexaEngine/Hexa.NET.ImGui) / [HexaGen.Runtime](https://github.com/HexaEngine/HexaGen) | [MIT](LICENCES/Hexa.NET.ImGui/LICENSE.txt) / [MIT](LICENCES/HexaGen.Runtime/LICENSE.txt) | Liaisons .NET/natives. |
| [Silk.NET.OpenGLES 2.23.0](https://github.com/dotnet/Silk.NET) | [MIT](https://licenses.nuget.org/MIT) | Liaisons OpenGL ES pour le rendu. |
| [Microsoft.Data.Sqlite 8.0.30](https://github.com/dotnet/efcore) | [MIT](https://licenses.nuget.org/MIT) et notices des composants natifs | Accès aux données locales ; conserver les notices SQLite et des autres packages transitifs. |
| [SDK Microsoft WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4191.47) | [Conditions Microsoft](THIRD_PARTY_NOTICES.md#microsoft-edge-webview2) | Connexion intégrée, pages marketplace et aide hors ligne sous Windows ; runtime navigateur installé séparément. |
| [Runtime .NET 8](https://github.com/dotnet/runtime) | [MIT et notices des composants](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) | Runtime inclus dans la distribution Windows. |
| [CyDoc 0.2.0](https://github.com/MrMybal/CyDoc) | [MIT](https://github.com/MrMybal/CyDoc/blob/9837f815cdaa67e3206f68e15d04f4700f040dbf/LICENSE) | Lecteur hors ligne avec modules image/gallery ; licence complète dans `Documentation/DocData/`. |
| [egs-api-rs](https://github.com/AchetaGames/egs-api-rs) | [MIT](THIRD_PARTY_NOTICES.md#egs-api-rs) | Code adapté pour les manifests/chunks Epic et la compatibilité Fab. |
| [CyMCPSDK 0.8.0](https://github.com/MrMybal/CyMCPSDK) | MIT | Chat intégré, outils MCP et tâches de réparation. |

### Génération documentaire et tests

| Bibliothèque · sources | Licence · texte | Utilisation / périmètre |
| --- | --- | --- |
| [marked](https://github.com/markedjs/marked), [PrismJS](https://github.com/PrismJS/prism), [esbuild](https://github.com/evanw/esbuild) | [MIT](https://licenses.nuget.org/MIT) | Compilation Markdown, coloration et assemblage lors de la génération ; pas des runtimes du lecteur installé. |
| [Happy DOM 21.0.4](https://github.com/capricorn86/happy-dom) | [MIT](https://licenses.nuget.org/MIT) | Tests DOM de documentation uniquement. |
| [xUnit](https://github.com/xunit/xunit) / [VSTest](https://github.com/microsoft/vstest) | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) / [MIT](https://licenses.nuget.org/MIT) | Tests .NET uniquement. |

Ces tableaux indexent les composants principaux ; ils ne constituent ni les notices transitives exhaustives ni une conclusion juridique de compatibilité. Conservez [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md), `LICENCES/`, les métadonnées des packages et le dossier `Licenses/` de la distribution. Les moteurs externes, Blender, les formats sources propriétaires et les marketplaces gardent leurs conditions propres.

<a id="documentation"></a>

## Références et liens

- [Documentation française](https://mrmybal.github.io/CyEngineHub/Documentation.html#/fr/welcome) · [Documentation anglaise](https://mrmybal.github.io/CyEngineHub/Documentation.html#/en/welcome) — le véritable lecteur HTML, également livré hors ligne.
- [Dépôt des sources](https://github.com/MrMybal/CyEngineHub) · [Releases](https://github.com/MrMybal/CyEngineHub/releases) · [Suivi des problèmes](https://github.com/MrMybal/CyEngineHub/issues).
- [Notes alpha.49](docs/releases/v2.0.0-alpha.49.md) · [Périmètre des licences](LICENSING.md).
- Références développeur : [architecture](docs/architecture.md), [SDK d’extensions](docs/extensions.md), [convertisseurs de sources](docs/source-converters.md), [configuration MCP optionnelle](extensions/builtin/cyenginehub.unreal-version-bridge/mcp/README.md).

<a id="optional-megascans-catalog-access"></a>

La recherche optionnelle dans le catalogue Megascans nécessite une clé autorisée configurée localement : voir la [configuration du catalogue](docs/quixel-local-configuration.md). CyEngineHub est indépendant d’Epic Games, Quixel, Unity et des autres éditeurs mentionnés.
