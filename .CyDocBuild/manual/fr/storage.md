---
id: storage
title: Stockage, quotas et nettoyage sûr
description: Lisez les mesures partielles, réglez les quotas et nettoyez les données générées.
section: Réglages et maintenance
parent: settings
order: 20
sourceRevision: 5
kind: guide
previous: settings
next: app-updates
---
# Stockage, quotas et nettoyage sûr {#storage-quotas-and-safe-cleaning}

Stockage est l’espace dédié à l’usage disque. Le démarrage lit son instantané ; l’analyse explicite parcourt les emplacements connus moteur/projet/DDC/Vault avec limites de temps/entrées, pas tous les disques. Mesures partielles et jonctions ignorées ne sont pas des totaux exacts.

## Lire les chiffres {#read-the-figures-correctly}

Par défaut, le Hub conserve les fichiers dans un **dossier sans compression** avec leur manifeste. Ils sont directement accessibles. **ZIP sans compression** regroupe les fichiers dans une archive. Les niveaux **Rapide**, **Moyen**, **Élevé** et **Ultra** activent la compression ZIP. Conservez le manifeste avec le contenu dans les deux cas.

Le quota tient compte de tous les fichiers du package, manifeste compris. Pour importer un kit, réservez les noms `content.zip` et `cyenginehub-package.json` ainsi que leurs variantes `.partial` au Hub. Si le kit contient l’un de ces fichiers à sa racine, renommez-le ou placez-le dans un sous-dossier avant l’import.

L’empreinte moteur/projet inclut déjà ses sous-dossiers générés. N’additionnez pas DDC ou Safe Clean comme des consommations indépendantes. Un quota limite le placement, sans réserver physiquement l’espace. Le premier emplacement activé des bibliothèques ordonnées disposant de quota et d’espace reçoit un nouveau package. Cache, téléchargement temporaire, package final, décompression et retour arrière peuvent coexister.

Une compression supérieure peut réduire le package final mais consomme temps/CPU et n’élimine pas le staging. Changer un réglage de dossier ne déplace pas l’existant. Gardez manifests/sidecars avec les contenus. Ne déplacez pas manuellement transferts actifs ou journaux.

## Safe Clean {#safe-clean}

```diagram
{"type":"flow","title":"Relire le plan avant suppression définitive","nodes":[{"id":"step-0","label":"Analyser les emplacements connus et vérifier les mesures partielles","x":20,"y":20,"width":576},{"id":"step-1","label":"Préparer le plan d’un dossier généré autorisé","x":20,"y":130,"width":576},{"id":"step-2","label":"Relire chemin exact, taille et suppression définitive","x":20,"y":240,"width":576},{"id":"step-3","label":"Confirmer ; nouvelle validation avant suppression","x":20,"y":350,"width":576},{"id":"step-4","label":"Réanalyser après réussite ou annulation","x":20,"y":460,"width":576}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"}],"description":"Seuls les dossiers générés pris en charge sont admissibles. Vérifiez le chemin exact puis relancez l’analyse après une opération terminée ou annulée."}
```

Safe Clean supprime définitivement des fichiers générés ; ce n’est pas la Corbeille. Les cibles projet comprennent Intermediate, Binaries, DerivedDataCache, Saved/Logs, Saved/Cooked et Saved/StagedBuilds, plus Engine/DerivedDataCache du moteur. La régénération peut être longue et exiger une toolchain fonctionnelle. Fermez les processus concernés. L’annulation peut laisser un nettoyage partiel.

Racines moteur/projet, dossiers arbitraires, DDC/Zen globaux/partagés, Vault Cache et objets Git/LFS ne sont pas des cibles générales de nettoyage. Inventorier n’autorise pas à supprimer. Un plan incomplet, modifié ou devenu lien doit être refusé. Préservez Source, Content, Config et téléchargements originaux.

Un dossier .cyenginehub-update avec journal peut contenir les octets indispensables au rollback ; consultez [mises à jour moteur](doc:engine-updates). Voir [téléchargements](doc:downloads) pour maîtriser le temporaire parallèle.
