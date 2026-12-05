# Assistant CyEngineHub et MCP

CyEngineHub utilise **CyMCPSDK 0.8.0** à la révision `721df76c33e49d7d7b05bb55dc388e2b2207184b`. Le script privilégie un dépôt `CyMCPSDK` voisin de CyEngineHub et en prend un instantané Git. Pour une autre copie locale contenant cette révision, renseignez `CYHUB_CYMCP_SOURCE` ou `-CyMcpSource`. En l’absence de copie locale, le script récupère la révision épinglée depuis le dépôt public.

```powershell
pwsh -NoProfile -File tools/ui/build-cyui-native.ps1 -CyMcpSource '../CyMCPSDK'
```

Le transport HTTP utilise libcurl. Sous Windows, le script compile libcurl 8.23.0 avec le même runtime MSVC statique que le pont : archive locale du SDK en priorité, sinon téléchargement depuis curl.se, avec contrôle SHA-256 épinglé. Pour une installation compatible déjà préparée, utilisez `-CurlRoot` ou `CURL_ROOT`. Sur les autres systèmes, CMake cherche `CURL::libcurl`. Les notices libcurl sont incluses dans le paquet.

Le pont `cimgui` relie statiquement Core, Platform, HTTP, MCP, AI et ChatUI. Le panneau partage le contexte ImGui du hub. Le pont exporte la révision compilée avec `cyhub_mcp_runtime`. Le paquet contient le même binaire et livre les notices et la révision sous `LICENCES/CyMCPSDK`.

## Découverte locale MCP

Lorsque MCP est actif, le même serveur HTTP publie `GET http://127.0.0.1:47842/.well-known/cymcp` (ou le port enregistré). L’annonce est accessible sans jeton dans les quatre profils et contient uniquement `protocol: "mcp"`, `name: "cyenginehub"`, la version du serveur MCP (`0.8.0`), `path: "/mcp"` et `requiresToken`. Ce dernier vaut `false` en Free et Local contrôlé, `true` en Jeton seul et Protégé. Aucun jeton, chemin personnel ou catalogue d’outils n’y figure. La réponse utilise `Cache-Control: no-store` et disparaît avec le serveur à la désactivation de MCP.

Le SDK fournit `probe_local_mcp` : Free et Local contrôlé sont identifiés comme actifs ; les profils avec jeton sont identifiés comme nécessitant une authentification grâce à l’annonce publique. Le scan des ports appartient à CyMCPHub. Le handler MCP séparé accepte uniquement JSON-RPC sur `/mcp`, tout en conservant le traitement et les droits existants de `/v1`. Dans cette intégration, ces deux routes utilisent le profil actif ; il n’existe pas d’authentification SDK distincte à contourner.

Le défaut Free s’applique aux nouveaux profils et aux préférences sans choix de profil. Les profils explicitement enregistrés, les limites et les permissions des profils contrôlés sont conservés.

Validation locale après construction : `ctest --test-dir artifacts/cyui-native -C Release --output-on-failure` vérifie l’annonce, `probe_local_mcp`, les droits HTTP et les callbacks du pont dans les quatre profils. Le scénario `dotnet run --project tools/qa/UsabilitySmoke -c Release -p:SkipBuildCyUiNative=true -- --assistant-only` exerce le chat, les commandes CLI/stdio/HTTP et les opérations métier réelles dans un profil de test isolé. Ajoutez `--assistant-hub-cli <chemin-vers-CyMCPHubMcp.exe>` pour vérifier aussi la découverte par scan des ports, sans configuration du connecteur.

## Assistant intégré

Dans **Paramètres → IA / MCP**, ouvrez **Assistant CyEngineHub**. En mode classique, le bouton **Ouvrir l’assistant** affiche le même panneau dans une fenêtre.

| Fournisseur | Configuration |
| --- | --- |
| `ollama` | Service local, par défaut `http://127.0.0.1:11434`. Utilisez un modèle installé qui prend en charge les outils. |
| `openai` | Responses API et variable d’environnement `OPENAI_API_KEY`. |
| `anthropic` | Messages API et variable d’environnement `ANTHROPIC_API_KEY`. |
| `openrouter` | API Chat Completions et variable d’environnement `OPENROUTER_API_KEY`. |

Détectez les fournisseurs ou renseignez le modèle. Un modèle vide laisse le SDK choisir dans le catalogue du fournisseur. Le panneau affiche le texte au fil de sa génération et permet d’interrompre une réponse. **Restaurer** recharge la dernière conversation locale du fournisseur. Les fichiers choisis avec **Joindre des fichiers** sont transmis selon les capacités du fournisseur. L’historique et les pièces jointes conservées par le SDK se trouvent sous `Assistant` dans le profil CyEngineHub. Les clés ne sont pas enregistrées dans les préférences du hub.

Dans les options du fournisseur, **Contexte API envoyé en Kio** vaut 0 par défaut. Une valeur positive borne la vue envoyée au fournisseur et **Tours récents** fixe le nombre de tours à conserver. Les instructions système, le tour actif et les échanges d’outils restent ensemble. Une demande active trop volumineuse est signalée avant l’envoi. L’historique et les sauvegardes restent complets. La projection ne produit pas de résumé automatique. Les anciennes préférences chargent le contexte complet par défaut.

Activez MCP pour que le chat et les clients externes puissent appeler les fonctions du hub. Le chat peut aussi utiliser un serveur MCP HTTP configuré dans **Fournisseur et outils d’autres applications**. Saisissez une URL HTTPS ou HTTP sur la boucle locale et les noms exacts des outils autorisés. Le SDK découvre leurs schémas et les présente au modèle avec le préfixe `remote.`. Si le serveur demande un jeton Bearer, fournissez `CYHUB_REMOTE_MCP_TOKEN` dans l’environnement du processus. Les schémas externes doivent relever du profil JSON Schema pris en charge par CyMCPSDK. Cette connexion couvre les serveurs HTTP. Le service Ollama et les poids de modèles s’installent séparément.

## Client MCP externe

Activez MCP dans **Paramètres → IA / MCP** et gardez CyEngineHub ouvert. Dans un client Streamable HTTP, utilisez l’adresse affichée, par défaut `http://127.0.0.1:47842/mcp`. Le port `0` demande à Windows d’attribuer un port libre. Le serveur écoute sur `127.0.0.1`.

| Profil | Connexion HTTP | Opérations exposées |
| --- | --- | --- |
| Free (par défaut) | Adresse seule | Exécution directe, avec validation des arguments |
| Local contrôlé | Adresse seule | Permissions et confirmations du hub |
| Jeton seul | Adresse et jeton Bearer | Exécution directe, avec validation des arguments |
| Protégé | Adresse et jeton Bearer | Permissions et confirmations du hub |

Les anciens réglages sans profil utilisent Free et conservent leurs limites. Chaque profil déjà enregistré est conservé. Tout processus local peut se connecter aux profils sans jeton. Pour Jeton seul et Protégé, copiez le jeton affiché dans le client HTTP. Le hub génère un nouveau jeton à chaque démarrage du serveur. Un changement de profil ou de port enregistré redémarre la connexion active.

Free et Local contrôlé acceptent aussi les anciens clients stdio. Fusionnez le bloc généré avec la configuration utilisée par votre client. Le bloc contient le chemin réel de `Mcp/CyEngineHub.Mcp.exe`. Exemple de bloc Codex dans `config.toml`

```toml
[mcp_servers.cyenginehub]
command = 'C:\Program Files\CyEngineHub\Mcp\CyEngineHub.Mcp.exe'
args = []
```

Les blocs Claude Desktop, Claude Code et OpenCode sont également disponibles dans cette page. Le proxy stdio relaie vers un pipe nommé limité au même compte système. Jeton seul et Protégé utilisent le transport HTTP avec Bearer. Le chat intégré appelle directement le même registre et applique les permissions du profil sélectionné.

## Commandes CLI

Sans verbe, les exécutables conservent leur transport MCP stdio et leurs anciennes options. Avec un verbe, la sortie standard contient un seul résultat JSON. Le CLI du hub accepte aussi `--url` avant le verbe. Pour Jeton seul ou Protégé, placez le jeton de la session dans une variable d’environnement et indiquez son nom avec `--token-env`.

```powershell
& .\Mcp\CyEngineHub.Mcp.exe --help
& .\Mcp\CyEngineHub.Mcp.exe list
& .\Mcp\CyEngineHub.Mcp.exe describe hub_targets
& .\Mcp\CyEngineHub.Mcp.exe call hub_targets
& .\Mcp\CyEngineHub.Mcp.exe call hub_propose --json-file .\proposition.json
& .\Mcp\CyEngineHub.Mcp.exe --url http://127.0.0.1:47842/mcp call hub_targets
& .\Mcp\CyEngineHub.Mcp.exe --url http://127.0.0.1:47842/mcp --token-env CYHUB_MCP_TOKEN list
```

Les opérations du hub utilisent l’instance ouverte avec MCP activé. Pour cibler un profil isolé, lancez son application avec `--mcp-pipe CyEngineHub.ProfilQA` et placez `--pipe CyEngineHub.ProfilQA` avant le verbe côté CLI. Les blocs de connexion de cette instance incluent ce même nom.

Le compagnon de réparation peut fonctionner sans interface. Il exige `--workspace` avec le dossier d’une tâche préparée par le hub. `call op_…` attend un état terminal et imprime le job, avec ses résultats ou son erreur. Les anciens clients stdio reçoivent toujours immédiatement le job à suivre.

| Code | Résultat |
| --- | --- |
| 0 | Succès |
| 1 | Transport, protocole ou démarrage |
| 2 | Usage ou argument JSON invalide |
| 3 | Outil inconnu, refus métier ou job en échec |
| 130 | Arrêt de la commande |

## Catalogue et options du SDK

Le hub utilise explicitement `ToolGateway`, même pour son petit catalogue. Le chat et `tools/list` exposent cinq outils : `cy_tools_search`, `cy_tools_describe`, `cy_tools_call`, `cy_resources_read` et `cy_resources_grep`. Code Mode ajoute `cy_tools_execute`. Aucun schéma métier complet ni lien documentaire n'est chargé dans le contexte initial. Cherchez une fonction, chargez son schéma puis appelez-la. Les dix fonctions du hub restent disponibles sous `hub.*` ; les opérations de réparation sous `repair.*`, les jobs sous `jobs.*` et les outils externes autorisés sous `remote.*`. Les descriptions complètes restent recherchables. Les anciens noms `hub_*`, `op_*` et `cy_*` restent appelables directement par MCP ; ils ne doublent pas les comptes de découverte.

`cy_tools_search({"view":"categories"})` renvoie les noms et comptes de fonctions. `{"category":"hub","query":"download"}` limite la recherche à cette catégorie exacte. Suivez `nextCursor` en conservant les filtres. `cy_tools_describe({"name":"hub.targets"})` charge uniquement le schéma choisi. `cy_tools_call({"name":"hub.targets","arguments":{}})` appelle le registre d'origine, avec ses schémas, annulations et autorisations. Les anciens appels directs gardent leur présentation, notamment les tableaux textuels des outils de liste. Le CLI `describe` sait également charger un schéma à travers le gateway.

### Grep natif et résultats retenus

```json
{"name":"cy_tools_call","arguments":{"name":"hub.tasks","arguments":{},"grep":{"text":"error","ignore_case":true,"limit":10,"context_lines":1}}}
```

L'opération s'exécute une seule fois. Le SDK filtre le résultat avant son envoi à l'agent et le conserve dans une ressource privée. Pour continuer, appelez `cy_resources_grep` avec `uri: resource.uri`, `cursor: nextCursor` et les mêmes options `text`, `ignore_case`, `limit`, `context_lines`. `cy_resources_read` permet aussi de suivre les manifestes/morceaux du résultat. Ne rejouez jamais une mutation pour obtenir une autre page. La recherche est littérale, le repli de casse est ASCII, le contexte est limité à 5 lignes et les pages à 100 correspondances. Aucun exécutable grep, shell ou accès implicite au disque n'est utilisé.

Chaque session pipe, serveur HTTP ou connexion de chat possède son registre de ressources ; le SDK lie les résultats privés au principal. Par défaut : 64 Mio en mémoire, 128 résultats, TTL de 5 minutes, curseurs grep de 60 secondes ; aucun stockage disque. Un échec `ResultFilterFailed` signifie que l'opération a déjà terminé : inspectez l'état avant de décider d'une nouvelle action. Les jobs persistés gardent le stockage de leur copie de réparation.

### Configuration et Code Mode optionnels

La compilation standard active `CYMCP_BUILD_CODE_MODE=ON` et lie `CyMCP::CodeMode`. `-CodeMode:$false` dans le script natif retire entièrement ce module. Le paramètre `-QuickJsSource` (ou `CYMCP_QUICKJS_SOURCE_DIR`) permet une compilation hors ligne avec QuickJS-NG 0.18.0, commit `d7215b0ad3fc2c562e8317fd9bca058fd4863804`. La licence est distribuée avec le binaire. C11 et C++20 sont requis.

Depuis alpha.49, Code Mode et l'index documentaire sont activés par défaut à l'exécution. Aucun contenu documentaire n'est lu par la découverte. `CYHUB_MCP_CONFIG` désigne un fichier JSON optionnel lu par l'application avant la création du registre et permet de remplacer ces valeurs. Exemple fourni dans `examples/mcp/gateway.json` :

```json
{"codeMode":true,"documentation":{"enabled":true}}
```

Redémarrez l'application après modification. Un binaire sans Code Mode rejette explicitement `codeMode:true`. Pour désactiver Code Mode, renseignez `codeMode:false` ; tous les appels simples, la découverte et le grep restent disponibles. Avec Code Mode actif :

```json
{"name":"cy_tools_execute","arguments":{"code":"const targets = await tools.call('hub.targets', {}); const tasks = await tools.call('hub.tasks', {}); return {targets:targets.items.length, tasks:tasks.items};"}}
```

JavaScript s'exécute dans l'application, via QuickJS statiquement lié, sans Node.js, shell, processus auxiliaire, accès implicite aux fichiers/réseau ni modules `std/os`. Les API natives conservent leurs contrôles et les résultats intermédiaires restent dans la VM. Limites SDK : 64 Mio de VM, 256 Kio de pile, 5 secondes de calcul actif, 1 Mio de source et 16 Mio par transfert JSON. Les handlers sont séquentiels ; les mutations terminées ne sont ni annulées ni rejouées en cas d'erreur. L'annulation native reste coopérative.

Le chat du hub utilise ses fournisseurs API. Les CLI externes Codex, Claude Code et OpenCode se connectent au MCP natif HTTP/stdio documenté plus haut. Aucun attachement dynamique non pris en charge n'est supposé ; `codex app-server` peut utiliser les outils dynamiques du SDK dans une application qui intègre cet adaptateur, ce qui n'est pas le fournisseur du chat actuel.

### Documentation à la demande

Avec `documentation.enabled:true` sans `entries`, l'application indexe son guide IA comme ressource `app://cyenginehub/documentation/ai` et son manuel complet CyDoc comme lien `file:` vers `Documentation/Documentation.html#/en/ai-mcp`. `cy_tools_search({"view":"documentation","kind":"ai"})` ou `kind:"app"` découvre les liens. L'index n'ouvre et ne télécharge aucun document. Seul `cy_resources_read` lit le guide, à la demande. Le lecteur CyDoc complet est un lien `readable:false` à ouvrir avec les capacités du client.

Pour personnaliser l'index, fournissez `documentation.entries` avec `id`, `title`, `uri`, `kind` (`ai`/`app`), `format`, et éventuellement `mimeType`, `description`, `language`, `version`. Formats : `cydoc`, `markdown`, `html`, `pdf`, `openapi` ou toute étiquette personnalisée. L'URI doit être absolue et les espaces encodés. Les liens web/file restent des métadonnées. Seul un `resourcePath` absolu explicitement choisi dans la configuration hôte enregistre une ressource lisible, limitée à 4 Mio par document. Sa première lecture fige un instantané ; un document modifié avant cette lecture avec une taille différente exige une reconnexion. Aucun chemin demandé par l'agent n'est ouvert.

### CyInsight et plateformes

`-Insight` active `CYMCP_ENABLE_INSIGHT` ; sinon aucune dépendance CyInsight n'est nécessaire. Le SDK utilise CyInsightLib **0.1.1**, commit `bc844721f2c1be0d037cc506be4f7d0d921329a4`, avec une seule bibliothèque partagée. `-CyInsightSource` permet de fournir ses sources locales. Le programme hôte possède une session unique, ouverte seulement si `CYHUB_TRACE_FILE` désigne un fichier, puis fermée après les objets métier et leurs workers. Les noms de traces sont statiques ; arguments, scripts, liens, erreurs dynamiques et résultats ne sont pas ajoutés aux captures. Sous Windows, le paquet copie `CyInsightLib.dll` et sa notice ; sur Linux, rendez le runtime commun accessible au chargeur.

Le gateway portable se compile avec `CYHUB_MCP_CORE_ONLY=ON` sans UI, HTTP ni adaptateur de processus. Ce chemin utilise le même code sur Windows, Linux et Android (NDK 26+, API 26). Cela ne porte pas l'interface desktop sur Android. Tests : `cmake --build <build>`, puis `ctest --test-dir <build> -C Release --parallel 4 --output-on-failure`. Les tests natifs couvrent les deux gateways, catégories, grep paginé sans rejeu, ressources/documentation différées, politiques, schémas et annulation. Le contrat HTTP vérifie aussi les quatre profils et les anciens noms.

## Opérations du hub

| Outil | Utilisation |
| --- | --- |
| `hub_search` | Chercher par mots dans les catalogues de packs possédés et locaux, avec pagination. |
| `hub_asset` | Lire les métadonnées et identifiants de variantes d’une fiche. |
| `hub_pack_files` | Rechercher les noms dans un dossier ou une archive enregistrés, sans extraction. |
| `hub_targets` | Lister projets et moteurs connus. |
| `hub_tasks` | Suivre les tâches, statuts et progressions. |
| `hub_options` | Lire le profil, les limites et les permissions effectives. |
| `hub_download_plan` | Estimer un transfert depuis les manifests disponibles. |
| `hub_download_batch` | Proposer ou mettre en file un lot selon le profil et ses permissions. |
| `hub_propose` | Proposer un classement, un téléchargement ou une installation pour une fiche connue. |
| `hub_proposals` | Lire l’état des propositions et les identifiants de tâches associés. |

Pour les outils de liste `hub_targets`, `hub_tasks` et `hub_proposals`, le contenu structuré contient `items`. La réponse textuelle conserve le tableau utilisé par les clients existants.

Dans Local contrôlé et Protégé, les permissions automatiques de classement, de téléchargement et d’installation sont indépendantes. Les opérations qui exigent une approbation apparaissent dans la page IA / MCP. Tous les profils vérifient les marketplaces activées, les variantes et les cibles. Les téléchargements réservés à Fab suivent le parcours du site. Désactiver MCP révoque les propositions en attente et laisse les tâches déjà engagées suivre leur cycle normal.

| Fonctions en dehors du registre général | Motif |
| --- | --- |
| Achats, comptes, cookies et jetons marketplace | Les transactions et l’authentification appartiennent au site officiel et à la session de l’utilisateur. |
| Création de projets, installation de moteurs, gestion de plugins, compilation et nettoyage | Ces flux ont leurs propres choix de cibles, prérequis et confirmations dans le hub. |
| Droits IA, suppression de fichiers, accès par chemin arbitraire et commandes système | Les droits restent sous contrôle de l’utilisateur et les appels sont limités au catalogue et aux opérations nommées. |
| Scripts de réparation Unreal | Ils exigent une copie de réparation précise et un consentement d’exécution distinct. |

## Réparation Unreal Version Bridge

Le compagnon de réparation utilise un registre CyMCPSDK propre à la copie de réparation. Utilisez le `mcp.json` créé par le hub. Les contrôles d’écriture et de compilation exigent le consentement distinct déjà enregistré dans la tâche. Pour une copie existante, la reprise dans le hub rafraîchit `mcp.json` avant la revalidation. Son format de tâche reste compatible.

Les opérations `op_*` retournent un job. Utilisez `cy_get_job` pour récupérer son statut et ses résultats, `cy_cancel_job` pour demander l’arrêt, `cy_list_jobs` pour retrouver les jobs et `cy_finish_task` pour nettoyer les rapports temporaires des jobs terminés. Les résultats historiques de `McpRuntime/state.sqlite3` restent lisibles. La publication reste une étape explicite du hub après validation dans le moteur cible. [Détail des opérations de réparation](../extensions/builtin/cyenginehub.unreal-version-bridge/mcp/README.md)
