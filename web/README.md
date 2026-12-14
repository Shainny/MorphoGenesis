# web - visualiseur et moteur JS

Moteur de simulation et visualiseur web **sans aucun build** : ouvrir
`index.html` dans un navigateur (desktop ou Android), y compris en
`file://` (scripts classiques, pas de modules ES).

## Fichiers

| Fichier | Rôle |
|---|---|
| `index.html` | UI complète (canvas 3D + panneau de contrôle), styles inclus |
| `js/morpho.js` | Espace de noms `Morpho`, `Vec3`, PRNG déterministe (mulberry32) |
| `js/genome.js` | Modèle génome + import/export JSON (même schéma que le C#) |
| `js/simulation.js` | Port fidèle de `Morphogenesis.Core.Simulation` (`run` + `step` incrémental) |
| `js/fitness.js` | Formes cibles (sphère/cube/cylindre) + fitness symétrique |
| `js/ga.js` | Algorithme génétique pas-à-pas (`GaRunner`) pour animer sans bloquer l'UI |
| `js/viewer3d.js` | Rendu 3D orthographique sur canvas 2D (orbite, zoom/pincement, tri en profondeur) |
| `js/samples.js` | Génomes d'exemple embarqués |
| `js/app.js` | Câblage de l'UI (lecture/pas à pas, cible, GA, import/export) |
| `genomes/*.json` | Génomes évolués prêts à importer |
| `tests/engine.test.mjs` | Tests Node du moteur : `node web/tests/engine.test.mjs` |

## Fonctionnement

- Les cellules sont dessinées comme des disques triés par profondeur ; la
  couleur encode le cycle de naissance (les cellules récentes sont plus
  vertes), la luminosité encode la profondeur.
- L'évolution tourne par lots de générations via `setInterval` (2 générations
  par tick) : l'UI reste réactive, la courbe de fitness se met à jour.
- La fitness affichée sous « Développement » est celle du développement
  complet du génome courant face à la cible sélectionnée.

## Règles

- Ce moteur est un **port fidèle** du C# (`src/Morphogenesis.Core`) : toute
  modification des règles de division ou du format JSON doit être répercutée
  des deux côtés et dans les deux suites de tests.
- Pas de framework, pas de dépendance, pas d'étape de build : les scripts
  doivent rester exécutables à la fois dans le navigateur (globalThis) et
  sous Node (`require`).
- Voir `AGENTS.md` de ce dossier et le `README.md` racine pour le schéma JSON
  et les règles de simulation.
