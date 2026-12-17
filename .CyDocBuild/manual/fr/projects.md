---
id: projects
title: Créer et ouvrir des projets
description: Choisissez Blueprint ou C++, un dossier et suivez la préparation initiale.
section: Moteurs et projets
order: 5
sourceRevision: 5
kind: guide
previous: engines
next: builds#build-a-project
---
# Créer et ouvrir des projets {#create-and-open-projects}

Utilisez Projets → Nouveau projet. La création Unreal comprend Projet & profil, Fonctionnalités, Plugins, Configuration INI, Collections et Post-création. Créer un projet est distinct de créer un profil réutilisable.

**Objectif :** créer un projet Unreal minimal, retrouver sa fiche et reconnaître la fin de sa préparation. Il faut un moteur Unreal installé et un dossier parent accessible en écriture. C++ nécessite aussi les outils Visual Studio C++ et le SDK Windows compatibles avec le moteur ; [vérifiez la chaîne d’outils](doc:builds#tools-and-prerequisites) au préalable. Pour un premier essai, laissez les fonctionnalités et scripts post-création facultatifs désactivés.

```image
{"id":"project-creation","src":"assets/screenshots/project-creation.png","alt":"Véritable formulaire de création avec projet et emplacements fictifs.","controls":"minimal"}
```

## Choix nécessaires {#required-choices}

```steps
{"items":[{"title":"Choisir le type et le moteur","body":"Choisissez Unreal puis Blueprint uniquement ou C++. Sélectionnez le moteur réellement installé ; son nom personnalisé, sa version et l’infobulle du chemin distinguent les builds.","result":"Le chemin sélectionné correspond au moteur souhaité. Blueprint seul évite la compilation initiale C++.","troubleshooting":"Si l’installation manque, vérifiez la [découverte des moteurs](doc:engines#managing-an-unreal-installation)."},{"title":"Nommer le projet et choisir son dossier parent","body":"Par exemple, saisissez `HubFirstProject` et sélectionnez un dossier d’essai existant et vide. Le hub y crée un sous-dossier de projet. Choisissez une destination qui ne contient pas déjà ce projet.","result":"La destination désigne un nouveau dossier de projet, distinct de l’installation moteur."},{"title":"Relire la composition","body":"Choisissez un profil et examinez fonctionnalités, plugins et aperçu INI. Collections et actions post-création restent facultatives. Lisez la [priorité des profils](doc:profiles#configuration-precedence) avant de combiner des surcharges.","result":"Les choix finaux contiennent uniquement les plugins et réglages à créer."},{"title":"Créer et suivre la préparation","body":"Confirmez la création. Examinez la nouvelle fiche projet et Actions. Pour C++, attendez la génération des fichiers et la compilation initiale de l’éditeur avant de juger le résultat.","result":"La fiche projet s’ouvre. La préparation C++ expose les fichiers générés et le résultat de compilation ; un `.uproject` seul ne prouve pas que tout est terminé.","troubleshooting":"Consultez [Solution ou compilation initiale absente](doc:builds#missing-solution-or-initial-build) et corrigez la première erreur de préparation avant de réessayer."}]}
```

```diagram
{"type":"flow","title":"Création et préparation initiale du projet","nodes":[{"id":"step-0","label":"Valider nom, dossier parent et moteur précis","x":20,"y":20,"width":696},{"id":"step-1","label":"Écrire le descripteur, les sources/configurations et le template de plugin demandé","x":20,"y":130,"width":696},{"id":"step-2","label":"Générer les fichiers de projet pour C++","x":20,"y":240,"width":696},{"id":"step-3","label":"Mettre en file le build éditeur initial si nécessaire","x":20,"y":350,"width":696},{"id":"step-4","label":"Ouvrir la fiche du nouveau projet ; suivre préparation et compilation","x":20,"y":460,"width":696}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"}],"description":"La génération des fichiers et la compilation initiale de l’éditeur concernent les projets C++. Vérifiez Actions avant d’ouvrir le projet terminé."}
```

## Utiliser les plugins par défaut du moteur {#engine-plugin-defaults}

Dans **Projet & profil** ou **Plugins**, cochez **Utiliser les valeurs par défaut du moteur**. Unreal décide quels plugins charger. Pour les projets Blueprint comme C++, CyEngineHub omet les champs `Plugins` et `DisableEnginePluginsByDefault` du `.uproject`. Vous pouvez ainsi créer le projet même si le profil Standard demande un plugin absent de votre moteur, tel que `EnhancedInput`.

Les réglages INI du profil, des packs et vos modifications manuelles restent actifs. Tant que la case est cochée, les choix de plugins du formulaire sont ignorés. Décochez-la pour rétablir ces choix. Si vous lancez aussi le script intégré **Créer un plugin**, il crée les fichiers du plugin et laisse Unreal gérer son activation.

## Si « Créer le projet » est grisé {#repair-project-creation}

1. Survolez **Créer le projet**. L’infobulle indique le moteur et la cause du blocage. Si l’analyse des plugins est en cours, attendez la fin. Si aucun plugin n’est détecté, vérifiez l’installation sélectionnée et cliquez sur **Relancer l’analyse**.
2. Survolez **Corriger automatiquement** pour connaître les changements proposés. Par exemple, si le profil Standard demande `EnhancedInput` et que votre installation Unreal 4.25 ne le contient pas, la correction omet ce plugin pour ce projet. Appliquez la correction et vérifiez le message à côté du bouton. **Annuler la correction** rétablit vos choix précédents. Le profil enregistré et l’installation du moteur restent intacts.
3. Si une fonctionnalité choisie ou un autre plugin exige le plugin absent, vérifiez les onglets **Fonctionnalités** et **Plugins**. Décochez la fonctionnalité si vous pouvez vous en passer ou choisissez un moteur qui fournit la dépendance. Pour une erreur INI, cliquez sur **Voir l’erreur INI** et corrigez la ligne indiquée. Réinitialiser ce fichier efface ses modifications manuelles.
4. Une fois le blocage levé, cliquez sur **Créer le projet**. La correction laisse le formulaire ouvert pour vous permettre de vérifier les réglages.

## Après création {#after-creation}

La fiche projet s’ouvre directement. La préparation C++ génère les fichiers de projet avant la compilation initiale ; recherchez la solution/les fichiers générés et consultez Actions si cette étape échoue. La présence du .uproject ne prouve pas que la préparation native est terminée. Le compilateur et le SDK Windows du moteur sélectionné doivent être disponibles.

La génération de plugin post-création propose les templates disponibles dans le moteur : Blank, Content Only, Blueprint Library ou modèles éditeur, par exemple. Ils dépendent des templates Plugin Browser de cette version. Un plugin C++ généré doit être compilé ; Content Only ne crée pas de module natif.

L’ouverture d’un projet existant utilise son association détectée. Corrigez volontairement une association manquante au lieu d’ouvrir avec une version choisie au hasard. Voir [profils](doc:profiles), [builds](doc:builds), [plugins](doc:plugins) et [dépannage](doc:troubleshooting).
