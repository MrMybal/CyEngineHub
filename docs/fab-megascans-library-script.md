# Ajouter les Megascans à sa bibliothèque Fab

Le script autonome [`fab-megascans-library.js`](../scripts/fab-megascans-library.js)
utilise la session de l'onglet Fab. Il ajoute uniquement les offres Standard dont
le prix de base est explicitement nul dans la fiche **et** dans la réponse de prix
actualisée. Il choisit Professional lorsqu'elle est gratuite, puis Personal.
Il ne télécharge pas les fichiers des assets.

Quixel a annoncé le retour de toute la bibliothèque gratuite le
[5 novembre 2026](https://quixel.com/news/update-megascans-are-going-free-again).
Les routes du site et les réponses publiques ont été examinées le 16 novembre
2026. Il s'agit d'un script indépendant, utilisant des routes internes susceptibles
de changer. Les tests locaux simulent la session ; l'ajout réel doit encore être
validé dans le navigateur connecté.

## Utilisation dans Chrome, Edge ou Firefox

1. Ouvrir <https://www.fab.com/sellers/Quixel%20Megascans> et se connecter.
   Ajouter d'abord manuellement un asset gratuit pour lire et valider personnellement
   les conditions éventuellement demandées par Fab.
2. Ouvrir le fichier JavaScript, sélectionner tout et copier son contenu.
3. Dans l'onglet Fab, ouvrir les outils de développement avec **F12**, choisir
   **Console**, coller le script et appuyer sur Entrée. Le collage seul ne fait
   aucun ajout. Si le navigateur avertit au sujet du collage de code, examiner
   le fichier et suivre ses indications uniquement après l'avoir vérifié.
4. Faire un essai en lecture seule :

   ```js
   await fabMegascans.run({ limit: 5 })
   ```

   Les « candidats » de cette analyse sont les produits absents de la bibliothèque ;
   leur gratuité sera vérifiée individuellement lors des ajouts.
5. Essayer cinq ajouts gratuits, puis consulter quelques fiches dans Ma bibliothèque :

   ```js
   await fabMegascans.run({ dryRun: false, limit: 5 })
   ```

6. Lancer tout le catalogue :

   ```js
   await fabMegascans.run({ dryRun: false })
   ```

Garder l'onglet ouvert, le compte connecté et l'ordinateur éveillé. Le parcours
complet peut durer plusieurs heures : les requêtes sont séquentielles et espacées
d'au moins 500 ms. Le navigateur peut aussi ralentir un onglet en arrière-plan.

Pour arrêter et afficher le bilan :

```js
fabMegascans.stop()
fabMegascans.report()
```

Un ajout déjà envoyé peut aboutir avant l'arrêt. Après une interruption, recoller
le script si nécessaire et relancer la même commande. Les identifiants des ajouts
confirmés sont enregistrés dans le stockage local de Fab, séparément pour chaque
compte. Les fiches déjà présentes sont aussi lues dans la bibliothèque acquise.
La reprise reparcourt le catalogue depuis le début en sautant ces fiches.
Effacer les données du site efface cette sauvegarde locale.

## Exhaustivité et erreurs

Le 16 novembre 2026, le décompte public indiquait **22 620** produits pour ce
vendeur, dont 11 053 matériaux. Le script répartit la recherche en catégories
pour éviter les très grandes paginations, puis compare les nombres d'identifiants
uniques aux décomptes annoncés. Il refuse les catégories manquantes, les curseurs
répétés et les résultats d'un autre vendeur. Un catalogue qui évolue pendant le
traitement peut nécessiter un nouveau parcours.

`fullCatalogue: true` dans le bilan signifie que tout le catalogue annoncé a été
parcouru. Examiner aussi `excluded`, `exclusions` et `error` : un parcours complet
peut contenir des produits dont la gratuité n'a pas été confirmée. Un essai limité
rapporte `fullCatalogue: false`.

Les redirections, pages HTML de vérification, changements de compte et erreurs
d'authentification interrompent le traitement. Les réponses GET 429 et 5xx ont
des reprises limitées avec attente. Un POST échoué n'est jamais réessayé
automatiquement ; vérifier Fab et relancer. Le script ne résout pas les CAPTCHA
et ne valide pas les contrats à la place de l'utilisateur.

Il n'exporte aucun identifiant de connexion. Seul le cookie anti-CSRF de Fab est
lu en mémoire pour l'en-tête de la requête d'ajout, à destination de la même
origine. Aucune route de paiement n'est autorisée et aucun téléchargement n'est
lancé. Un verrou empêche deux instances d'ajout dans des onglets du même profil.

## Tests locaux

```powershell
node --check scripts/fab-megascans-library.js
node --test scripts/fab-megascans-library.test.cjs
```

Ces tests n'accèdent à aucun compte et ne réalisent aucune acquisition réelle.
