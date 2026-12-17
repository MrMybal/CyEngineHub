---
id: install
title: Installer un pack dans des projets
description: Choisissez les cibles, variantes, scripts et options de conflit avant installation.
section: Assets et bibliothèques
parent: library
order: 13
sourceRevision: 4
kind: guide
previous: downloads
next: conversion
---
# Installer un pack dans des projets {#install-a-pack-into-projects}

Installer copie/importe dans une cible. Télécharger stocke un package de bibliothèque. Convertir prépare éventuellement une autre représentation avant installation. Choisissez l’action adaptée au lieu de les confondre.

**Objectif :** installer un petit pack de confiance dans un projet jetable et le vérifier dans l’éditeur. Préparez un projet enregistré, le moteur correspondant, un package local utilisable ou une variante téléchargeable autorisée, et assez de place pour la préparation et la destination. Sauvegardez tout projet existant que vous souhaitez modifier.

## Contrôler la fenêtre d’installation {#review-the-installation-window}

La recherche et les filtres conservent les cases cochées. Si une cible est masquée, cliquez sur **Voir la sélection**. Les filtres s’effacent et les cibles cochées apparaissent en tête avec leurs chemins. Vérifiez ces chemins avant de lancer l’installation. Le forçage exige aussi cette vérification et se désactive au changement de produit.

```steps
{"items":[{"title":"Choisir une cible","body":"Ouvrez la fiche produit ou package local et choisissez Installer/configurer l’installation. Pour cet essai, sélectionnez un seul projet jetable. Recherche et filtre compatibles uniquement déterminent les cibles visibles.","result":"La cible sélectionnée affiche le chemin du projet et le moteur attendus.","troubleshooting":"Désactivez le filtre compatibles uniquement pour examiner les cibles masquées, puis vérifiez leur [association moteur](doc:projects)."},{"title":"Faire correspondre le package à la cible","body":"Examinez variante, version moteur et plateforme. Préférez le package local exact utilisable. Lisez les avertissements de compatibilité avant de choisir une autre variante.","result":"Vous savez quels fichiers locaux ou quel téléchargement l’opération utilisera.","troubleshooting":"Si le pack doit être téléchargé à nouveau, comparez son identité et son chemin aux [conditions de réutilisation locale](doc:downloads#local-reuse-and-restart-boundaries)."},{"title":"Contrôler méthode et conflits","body":"Choisissez la méthode ou chaîne pour cette cible. Ouvrez Configurer et vérifiez moteurs source/cible, sous-dossier de destination, politique de conflits et option de dérivé éventuelle.","result":"La méthode correspond au contenu et la destination est volontaire. Consultez d’abord la [conversion](doc:conversion) si un bridge est nécessaire."},{"title":"Confirmer et vérifier","body":"Choisissez Installer dans les cibles. Suivez Actions jusqu’à un état terminal, puis ouvrez le projet dans l’éditeur cible et examinez les assets installés.","result":"La tâche se termine et l’éditeur charge le contenu et les dépendances attendus.","troubleshooting":"Consultez [Vérifier le résultat](doc:install#verify-the-result) et le [dépannage](doc:troubleshooting#common-symptoms) si la tâche attend, échoue ou si du contenu manque dans l’éditeur."}]}
```

## Scripts et forçage explicite {#scripts-and-explicit-force}

Import de contenu natif, installation de plugin, import RAW et conversion de version sont des méthodes différentes. Une chaîne peut préparer les données avant l’installation finale ; ordre et types de sortie déclarés comptent. Actualisez les scripts après ajout d’un script local de confiance.

L’option explicite de forçage/bypass permet de tenter la méthode choisie malgré des avertissements de compatibilité ; elle ne rend pas une sérialisation non prise en charge fonctionnelle, ne donne pas de droits fournisseur et ne fournit pas les outils/fichiers absents. Le succès n’est pas garanti. Gardez une sauvegarde indépendante et contrôlez toujours la cible affichée.

Choisissez les conflits volontairement. Sauvegardes et reçus ne couvrent que les parcours qui les prennent en charge ; un script externe n’est pas nécessairement transactionnel. Les imports dans l’éditeur ouvert sont plus stricts et n’écrasent pas les assets existants. Fermez éditeurs/builds conflictuels lorsqu’un accès exclusif est requis.

## Vérifier le résultat {#verify-the-result}

L’annulation d’un import attend que le projet soit libre et vérifie les fichiers et les sauvegardes avant de les déplacer. Si une restauration Unreal reste incomplète, conservez le dossier de récupération indiqué dans le message et comparez ses fichiers avec ceux du projet avant de reprendre.

Suivez Actions jusqu’à préparation, import et validation. Ouvrez le projet lié, rechargez le contenu dans le moteur cible et examinez dépendances, matériaux et Blueprints. Un transfert à 100 % n’est pas la fin de l’installation. Conservez les rapports des conversions en échec ou approximatives. Voir [conversion](doc:conversion), [plugins](doc:plugins) et [dérivés](doc:derivatives).
