---
id: engine-updates
title: Mettre à jour un moteur Unreal officiel
description: Appliquez un patch Unreal officiel et comprenez ses besoins disque.
section: Moteurs et projets
parent: engines
order: 3
sourceRevision: 5
kind: guide
previous: engines
next: engines
---
# Mettre à jour un moteur Unreal officiel {#updating-an-official-unreal-engine}

Les patchs moteur sont distincts des [mises à jour de CyEngineHub](doc:app-updates). Une installation officielle utilise les métadonnées de distribution Epic ; un moteur source/Git suit son dépôt. L’affichage d’une nouvelle révision ne prouve pas son installation.

## Ajouter des composants à plusieurs moteurs {#queue-engine-components}

1. Fermez l’éditeur du moteur concerné. Dans **Moteurs**, ouvrez sa fiche, puis **Options d’installation → Modifier**.
2. Cochez les composants voulus et cliquez sur **Ajouter à la file**. Ouvrez aussitôt la fiche du moteur suivant et répétez ces étapes.
3. Suivez les transferts dans **Téléchargements**. La limite choisie dans **Paramètres → Téléchargements** est commune aux moteurs Unreal, à leurs composants, à Fab et à Megascans. Vous pouvez lancer des demandes pour différents moteurs en parallèle. Une seule modification par installation peut être en attente ou en cours.
4. Après le dernier bloc, l’opération passe dans **Actions**. Une place de téléchargement se libère immédiatement, même si les fichiers attendent encore une place sur le disque. Chaque phase affiche son propre pourcentage. Attendez la fin de l’installation avant de relancer l’éditeur.

Le hub accepte deux installations simultanées par disque local et quatre au total. Un patch peut encore télécharger des blocs pendant la préparation de ses différences. Il libère sa place de transfert avant d’appliquer les modifications au moteur.

En cas d’échec, lisez le détail en rouge dans la file. Un clic droit permet de copier l’erreur. Cliquez sur **Reprendre** pour relancer la sélection du moteur concerné avec le cache vérifié. Après un redémarrage du hub, sélectionnez à nouveau les composants pour réutiliser ce cache.

## Appliquer un patch {#apply-a-patch}

1. Connectez Epic/Fab, ouvrez la fiche du moteur précis et vérifiez sa révision officielle. Utilisez l’action de mise à jour de la fiche ou du menu contextuel lorsqu’une révision supérieure est disponible.
2. Fermez les éditeurs et compilations utilisant cette installation. Contrôlez le dossier existant affiché, pas le chemin d’une seconde installation.
3. Confirmez. Suivez le transfert dans **Téléchargements**, puis l’installation dans **Actions**. Le plan de patch figure dans la fiche moteur.
4. Après réussite, actualisez la découverte et vérifiez Build.version/la version du moteur. Rouvrez l’éditeur seulement lorsque la tâche est terminée.

```diagram
{"type":"flow","title":"Patch moteur officiel et récupération","nodes":[{"id":"step-0","label":"Lire le manifest cible et vérifier les empreintes des fichiers installés","x":20,"y":20,"width":712},{"id":"step-1","label":"Réutiliser les blocs locaux vérifiés ; télécharger les manquants avec un cache borné","x":20,"y":130,"width":712},{"id":"step-2","label":"Préparer les plages modifiées et leurs octets d’origine pour l’annulation","x":20,"y":240,"width":712},{"id":"step-3","label":"Vérifier les empreintes cibles, verrouiller les originaux et publier le journal","x":20,"y":350,"width":712},{"id":"step-4","label":"Appliquer les plages ; enregistrer Build.version en dernier","x":20,"y":460,"width":712},{"id":"step-5","label":"Succès : nettoyer le temporaire / Échec : restaurer les octets journalisés","x":20,"y":570,"width":712}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"},{"from":"step-4","to":"step-5"}],"description":"Le patch prépare les modifications vérifiées et les données de récupération avant de modifier le moteur installé. Gardez le journal jusqu’à la réussite ou la récupération prise en charge."}
```

## Comprendre l’espace disque {#understanding-disk-estimates}

L’outil ne reconstruit plus chaque binaire modifié sous forme d’une copie complète. Il prépare les différences et les octets de retour arrière. Le premier chiffre est explicitement une réserve minimale avant mesure de ces différences. L’espace libre est contrôlé pendant la préparation ; le plan mesuré distingue transfert réseau, deltas réversibles, cache borné, croissance, métadonnées et marge. Les deltas déjà préparés et vérifiés peuvent être réutilisés.

Un patch peut néanmoins apporter beaucoup de données nouvelles ou entièrement différentes. Son téléchargement n’est pas son espace supplémentaire, et aucun des deux n’équivaut automatiquement à la taille du moteur. Les tags installés servent à éviter l’ajout de plateformes optionnelles absentes. Ajouter des composants reste un choix d’installation explicite.

## Interruption et restrictions {#interruption-and-restrictions}

Le patch en place sécurisé requiert actuellement Windows. Empreintes et verrous exclusifs empêchent une validation sur des binaires modifiés ou utilisés ; les liens physiques multiples sont refusés. Une annulation ou un échec tente la restauration par journal. La tentative suivante récupère une transaction interrompue avant de travailler. Ne supprimez pas manuellement un staging contenant un journal : il peut conserver les seuls octets de retour arrière. Un fichier lock restant ne prouve ni tâche active ni révision installée.

Consultez le [dépannage](doc:troubleshooting) en cas de manque d’espace, verrouillage ou échec de récupération. Gardez des sauvegardes indépendantes ; les tests ne qualifient pas tous les patchs commerciaux.
