---
id: troubleshooting
title: Dépannage et diagnostics utiles
description: Identifiez les échecs courants et récupérez sans perdre les données originales.
section: Bien démarrer
parent: welcome
order: 23
sourceRevision: 3
kind: guide
previous:
next:
---
# Dépannage et diagnostics utiles {#troubleshooting-and-useful-diagnostics}

Partez de la tâche exacte, du chemin moteur/projet, de l’artefact/plateforme choisi et de la première erreur significative. Réessayez après correction, pas en remettant la même demande en file. Phase et état terminal comptent plus qu’un pourcentage isolé.

## Symptômes fréquents {#common-symptoms}

Ouvrez le symptôme correspondant à votre tâche, appliquez le contrôle puis vérifiez le résultat attendu.

```details
{"title":"Moteur absent ou noms identiques","body":"**Contrôle et solution**\n\nVérifiez les racines, actualisez et examinez chemins et alias dans [Moteurs](doc:engines#managing-an-unreal-installation). Renommer l’affichage ne modifie ni enregistrement ni dossiers.\n\n**Résultat attendu**\n\nL’installation souhaitée affiche le chemin et la version attendus."}
```

```details
{"title":"Solution C++ ou compilation initiale absente","body":"**Contrôle et solution**\n\nVérifiez Blueprint seul ou C++, moteur choisi et Visual Studio C++/SDK. Corrigez la première erreur de génération avant compilation : [guide de préparation](doc:builds#missing-solution-or-initial-build).\n\n**Résultat attendu**\n\nLa génération des fichiers se termine, puis le build Editor réussit. Blueprint seul n’exige pas cette compilation initiale."}
```

```details
{"title":"Un pack local est retéléchargé","body":"**Contrôle et solution**\n\nComparez identité source/artefact, moteur/plateforme et chemin enregistré avec la [réutilisation locale](doc:downloads#local-reuse-and-restart-boundaries). Restaurez ou réimportez les fichiers absents avant de choisir la variante locale.\n\n**Résultat attendu**\n\nLe plan d’installation sélectionne le package local exact utilisable."}
```

```details
{"title":"L’installation reste en attente","body":"**Contrôle et solution**\n\nExaminez tâches actives, destinations communes, verrous de source et budgets disque. Attendez la fin de la tâche conflictuelle ou corrigez son erreur ; voir [planification](doc:downloads#why-a-task-may-wait).\n\n**Résultat attendu**\n\nLa tâche passe en préparation/exécution lorsque la ressource se libère."}
```

```details
{"title":"La conversion échoue","body":"**Contrôle et solution**\n\nLisez le rapport : classes non prises en charge, dépendances, builds d’adaptateurs et erreurs d’outils. Fournissez l’outil/adaptateur requis ou choisissez un parcours pris en charge dans [Conversion](doc:conversion). Forcer n’ajoute pas cette prise en charge.\n\n**Résultat attendu**\n\nLa validation réussit et l’éditeur cible recharge le résultat avec ses dépendances."}
```

```details
{"title":"Connexion web vide ou refusée","body":"**Contrôle et solution**\n\nVérifiez WebView2 et la disponibilité du fournisseur. Pour Epic, utilisez la [connexion manuelle](doc:fab#sign-in) proposée. Gardez TLS et les contrôles de compte actifs.\n\n**Résultat attendu**\n\nLa connexion concernée est authentifiée et son catalogue s’actualise."}
```

```details
{"title":"La galerie produit n’a qu’une image ou une description de repli","body":"**Contrôle et solution**\n\nRelancez la demande de métadonnées depuis la fiche ; voir [inspection d’asset](doc:library#find-and-inspect-an-asset). Le fournisseur peut ne proposer qu’une couverture.\n\n**Résultat attendu**\n\nLes images disponibles se chargent, ou la limite du catalogue reste explicite."}
```

```details
{"title":"Un patch moteur manque de place","body":"**Contrôle et solution**\n\nDistinguez réseau, deltas/cache temporaires et croissance finale avec les [estimations disque](doc:engine-updates#understanding-disk-estimates). Vérifiez la version du hub exécuté et l’espace du volume concerné.\n\n**Résultat attendu**\n\nLe plan mesuré passe ses contrôles d’espace. Gardez les journaux jusqu’à la fin ou la récupération prise en charge."}
```

```details
{"title":"Le plugin Unreal ne se connecte pas ou ne charge pas","body":"**Contrôle et solution**\n\nVérifiez build moteur exact, compilateur, activation, connexion au hub et association projet dans la [préparation du plugin](doc:editor-plugin#install-and-connect). Après déconnexion, examinez Actions avant de réessayer.\n\n**Résultat attendu**\n\nLe plugin se connecte au hub lancé et affiche le bon projet ouvert."}
```

## Aide, recherche et données personnelles de lecture {#help-reader}

```details
{"title":"Aide / F1 est vide ou une ressource manque","body":"Vérifiez que `Documentation/Documentation.html` et tout son dossier `DocData/` sont présents ensemble. Extrayez l’archive complète de l’application ou réparez l’installation ; ne copiez pas le HTML seul. Si WebView2 est indisponible, utilisez Navigateur avec le même HTML local. La réussite se reconnaît à l’ouverture de l’accueil et de sa galerie sans serveur ni connexion."}
```

```details
{"title":"La recherche ne trouve pas un guide","body":"Effacez les filtres de contenu et de langage du code, raccourcissez la requête et vérifiez la langue du manuel. Un résultat de section ouvre le titre correspondant. Utilisez le [tableau des parcours](doc:welcome#choose-your-path) si vous ne connaissez pas le terme. La réussite se reconnaît à l’ouverture du bon chapitre ou de la bonne section."}
```

```details
{"title":"Favoris ou notes disparaissent après fermeture","body":"Lisez l’avertissement de stockage du lecteur. Le navigateur/WebView peut bloquer ou saturer le stockage local, ou utiliser un autre profil. Conservez le même profil et exportez les données personnelles avant de fermer une session qui ne peut pas les enregistrer. Le JSON exporté est une sauvegarde ; le lecteur n’a pas de commande d’import intégrée. La réussite se reconnaît à la conservation d’un nouveau favori d’essai après réouverture du même profil."}
```

## Récupération sûre {#safe-recovery}

Ne supprimez pas journal/deltas moteur, sauvegarde de plugin ou seul atelier de dérivé pour débloquer une tâche. Fermez les utilisateurs des fichiers, gardez les rapports et laissez agir la récupération/annulation prise en charge. Si le rollback échoue lui-même, conservez journal et sauvegardes pour diagnostic. Aucun nettoyage global de Source, Content, Config ou assets achetés.

## Signaler un bug {#reporting-a-bug}

Notez version du logiciel, opération, variante, version cible, phase et séquence minimale. Utilisez un projet/asset jetable si possible. Masquez noms d’utilisateur, chemins propriétaires, identifiants de compte, secrets, URL signées, inventaires de file et noms d’assets privés dans captures/logs. Ne publiez pas un pack acheté pour reproduire le problème.

Ouvrez le [suivi des problèmes du projet](https://github.com/MrMybal/CyEngineHub/issues) uniquement si vous choisissez le réseau. Le manuel reste hors ligne. Voir [stockage](doc:storage), [téléchargements](doc:downloads), [conversion](doc:conversion) et [builds](doc:builds).
