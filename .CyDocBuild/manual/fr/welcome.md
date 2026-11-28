---
id: welcome
title: Bienvenue dans CyEngineHub
description: Préparez votre espace de travail et apprenez à utiliser le manuel.
section: Bien démarrer
order: 0
sourceRevision: 3
kind: guide
previous:
next: navigation
---
# Bienvenue dans CyEngineHub {#welcome-to-cyenginehub}

CyEngineHub rassemble vos moteurs installés, projets et bibliothèques d’assets dans un espace de travail Windows. Il permet de retrouver le bon moteur, créer un projet, préparer un package et suivre son installation. Unreal Engine possède l’intégration la plus complète ; les autres moteurs et connecteurs marketplace ont chacun leurs opérations prises en charge.

Ce manuel couvre les fonctions Alpha de l’application. Il est embarqué : lecture, recherche, schémas et illustrations fonctionnent sans compte ni réseau. L’acquisition de moteurs ou d’assets nécessite toujours le service du fournisseur, votre compte et les droits correspondants.

## Première utilisation {#first-session}

**Objectif :** identifier un moteur installé et un projet avant tout transfert ou installation. Préparez les dossiers du moteur et du projet ; un compte marketplace reste facultatif pour cette première utilisation.

```steps
{"items":[{"title":"Choisir les dossiers à découvrir","body":"Ouvrez Paramètres et configurez les fournisseurs de moteurs et les emplacements de projets utilisés. Choisissez des dossiers connus plutôt qu’un disque entier.","result":"Les racines configurées correspondent aux vrais dossiers de vos moteurs et projets.","troubleshooting":"Si vous n’avez pas encore de moteur, consultez le [chapitre Moteurs](doc:engines) avant de poursuivre."},{"title":"Examiner le moteur détecté","body":"Actualisez Moteurs, ouvrez une installation et vérifiez son chemin, sa version exacte et son nom d’affichage local.","result":"Vous pouvez distinguer cette installation d’une autre build portant la même version.","troubleshooting":"Pour une installation absente ou des noms identiques, consultez les [symptômes fréquents](doc:troubleshooting#common-symptoms)."},{"title":"Ouvrir ou créer un projet","body":"Actualisez Projets et vérifiez l’association moteur d’un projet, ou suivez [Créer et ouvrir des projets](doc:projects#required-choices) dans un nouveau dossier.","result":"La fiche projet désigne le bon projet et le moteur installé souhaité. La préparation C++ peut encore être en cours dans Actions.","troubleshooting":"Consultez la [préparation de projet](doc:builds#missing-solution-or-initial-build) si la génération ou la compilation initiale échoue."}]}
```

Pour les assets, connectez uniquement la marketplace nécessaire et configurez d’abord son dossier de téléchargement, ses bibliothèques, quotas et compression. Essayez ensuite un petit pack de confiance dans un projet jetable avec le [guide d’installation](doc:install).

```diagram
{"type":"flow","title":"De la préparation à l’installation vérifiée","nodes":[{"id":"step-0","label":"Configurer les emplacements connus des moteurs et projets","x":20,"y":20,"width":536},{"id":"step-1","label":"Vérifier les installations et leurs associations","x":20,"y":130,"width":536},{"id":"step-2","label":"Choisir une variante précise ou une source locale","x":20,"y":240,"width":536},{"id":"step-3","label":"Contrôler la cible, le script et ses options","x":20,"y":350,"width":536},{"id":"step-4","label":"Confirmer, suivre la tâche, puis vérifier dans l’éditeur cible","x":20,"y":460,"width":536}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"}],"description":"Commencez par les dossiers connus ; sélection et installation des assets viennent après l’identification du moteur et du projet."}
```

## Utiliser ce manuel {#how-this-manual-works}

Aide / F1 ouvre le lecteur CyDoc embarqué dans sa propre fenêtre, depuis une URL de fichier local. F1 cible l’écran courant de l’application. Choisissez English ou Français dans la barre d’outils ; l’anglais est la langue initiale et la langue de l’aide est indépendante de l’interface partiellement traduite. Les boutons Précédent et Suivant de la fenêtre suivent les articles visités. Les liens Précédent et Suivant sous l’article suivent son parcours de lecture. Retour ferme l’aide sans changer l’écran de l’application. Si WebView2 est absent, Navigateur ouvre les mêmes fichiers hors ligne dans votre navigateur installé.

Utilisez la commande d’agrandissement de l’image : elle reste dans la fenêtre. Molette pour zoomer, glisser pour déplacer, Recentrer pour réinitialiser. La barre minimale donne aussi accès aux annotations. Les schémas proposent Agrandir le schéma et une description textuelle dépliable de leurs éléments et connexions. Échap ferme l’agrandissement, la recherche ou le menu sans fermer le manuel. Les captures utilisent des données fictives et montrent les libellés français de l’application ; les légendes suivent la langue du manuel.

Recherchez depuis le champ en haut ou avec Ctrl+K. Les résultats peuvent ouvrir directement la section correspondante ; effacez les filtres de contenu ou de langage du code s’ils masquent le guide souhaité. Dépliez une rubrique latérale pour voir ses sous-pages. Le fil d’Ariane indique les parents de la rubrique, indépendamment du parcours de lecture. Survolez un titre ou donnez-lui le focus pour lire son nom complet et sa description. Le mode lecture masque la navigation sur grand écran ; sur un écran étroit, le sommaire apparaît au-dessus de l’article. Les six thèmes du lecteur sont indépendants du thème de l’application.

Mon espace contient vos favoris et notes privés. Le lecteur mémorise les positions pendant la navigation et à la réouverture lorsque le stockage local est disponible. Si ce stockage est bloqué ou plein, les données personnelles restent disponibles pour la session en cours ; exportez-les avant de fermer.

```gallery
{"id":"workspace-gallery","title":"Choisir l’espace adapté à votre tâche","controls":"minimal","items":[{"type":"image","src":"assets/screenshots/engines.png","alt":"Catalogue moteur : distinguer les installations par leur libellé et leur chemin.","title":"Installations moteur","description":"Utilisez le catalogue pour choisir l’installation officielle ou source précise."},{"type":"image","src":"assets/screenshots/project-creation.png","alt":"Création de projet : choisir le moteur, le type de projet et le dossier parent.","title":"Créer un projet","description":"Vérifiez le type de projet et sa destination avant de confirmer sa création."},{"type":"image","src":"assets/screenshots/source-conversion.png","alt":"Conversion des sources : choisir un convertisseur et examiner les options moteur cible.","title":"Convertir des assets sources","description":"Préparez un dérivé sans modifier les fichiers originaux du fournisseur."}]}
```

## Choisir un parcours {#choose-your-path}

| Votre objectif | Commencer ici | Poursuivre avec |
| --- | --- | --- |
| Comprendre l’espace de travail | [Navigation](doc:navigation) | [Moteurs](doc:engines) → [Projets](doc:projects) → [Builds](doc:builds) |
| Installer un pack acquis | [Bibliothèque](doc:library) | [Fab](doc:fab) ou [une autre marketplace](doc:connectors) → [Téléchargements](doc:downloads) → [Installation](doc:install) |
| Préparer des assets pour une autre version moteur | [Conversion](doc:conversion) | [Dérivés locaux](doc:derivatives) |
| Configurer ou entretenir le hub | [Paramètres](doc:settings) | [Stockage](doc:storage) → [Mises à jour de l’application](doc:app-updates) |
| Reprendre après un échec | [Dépannage](doc:troubleshooting#common-symptoms) | Suivre le guide lié au symptôme |
| Étendre le hub | [Extensions et SDK](doc:extensions-sdk) | Références d’API publiques sous cette rubrique |

## Avant de modifier des données {#before-making-changes}

Conservez des sauvegardes indépendantes ou un suivi de versions. Une opération de fichiers réussie ne prouve pas que chaque shader, Blueprint ou plugin se comporte à l’identique dans un autre moteur. Lisez avertissements et rapports. Un connecteur activé n’est pas un compte connecté. Une build locale n’est pas nécessairement publiée sur GitHub.

Poursuivez avec [la navigation](doc:navigation), [la création de projet](doc:projects) ou [l’installation de packs](doc:install). En cas d’échec, consultez le [dépannage](doc:troubleshooting).
