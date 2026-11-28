---
id: library
title: Bibliothèque et packages locaux
description: Parcourez les assets, leurs variantes précises et leurs packages locaux.
section: Assets et bibliothèques
order: 8
sourceRevision: 3
kind: guide
previous: builds
next: fab#sign-in
---
# Bibliothèque et packages locaux {#asset-library-and-local-packages}

Bibliothèque distingue Fab, Megascans historique, packages locaux et connecteurs marketplace. Recherche et collections organisent le catalogue chargé ; elles n’acquièrent pas de produits non possédés. Une marketplace peut être activée sans compte connecté.

## Trouver et examiner un asset {#find-and-inspect-an-asset}

1. Choisissez la source et actualisez son catalogue si des données en ligne sont nécessaires. Le cache peut rester visible pendant l’actualisation ou une panne réseau.
2. Filtrez/recherchez, choisissez cartes ou lignes et ouvrez une fiche.
3. Lisez description, variantes moteur/plateforme et téléchargements locaux. Les liens sûrs sont cliquables ; le HTML est normalisé, pas exécuté comme une page web.
4. Utilisez miniatures/flèches et agrandissement de galerie. Certains replis catalogue ne contiennent qu’une couverture ; Réessayer la galerie demande des métadonnées supplémentaires, sans inventer les images indisponibles.
5. Choisissez volontairement Télécharger, Installer ou un dérivé local précis.

Collections et groupes de packs sont une organisation locale ; ils ne changent pas les droits fournisseur. Un groupe peut réunir packs et choix d’installation, mais chaque pack conserve type, licence et compatibilité propres. Masquer un produit ne supprime pas ses fichiers téléchargés.

## Contenu d’un package local {#what-a-local-package-contains}

Un package peut être un dossier ou un contenu compressé accompagné d’un JSON : source, variante, inventaire, version moteur connue, compression et dérivation. Conservez contenu et sidecar ensemble. Contenu Unreal natif, plugin, format d’échange et format inconnu sont distincts ; l’extension ZIP ne prouve pas l’installabilité.

Les bibliothèques ordonnées choisissent un emplacement activé adapté aux quotas et à l’espace. Changer un réglage ne migre pas automatiquement les anciens téléchargements. Un chemin local manquant doit être réparé/réimporté ; un package de même nom mais d’une autre plateforme ne doit pas être considéré identique.

Voir [Fab](doc:fab), [connecteurs](doc:connectors), [installation](doc:install), [dérivés](doc:derivatives) et [stockage](doc:storage).
