# Morphogenèse

Simulateur de formation d'organismes par division cellulaire, inspiré de
[LVBCell](https://github.com/Eclion/LVBCell). Une cellule lit séquentiellement
les gènes d'un génome ; chaque gène code la direction de division (vecteur 3D),
l'index de départ dans le génome de la cellule fille et le nombre de divisions
de cette fille. Au fil des cycles, un amas de cellules se développe et forme
une structure 3D. Un algorithme génétique recherche ensuite les génomes dont
le développement approche une forme cible (sphère, cube, cylindre).

## Contenu du dépôt

| Module | Rôle |
|---|---|
| `src/Morphogenesis.Core` | Moteur C# : génome, cellules, simulation, formes cibles, fitness, algorithme génétique, import/export JSON |
| `src/Morphogenesis.Console` | CLI .NET : `simulate` (développer un génome) et `evolve` (recherche d'un génome cible) |
| `src/Morphogenesis.Tests` | Tests xUnit du moteur C# |
| `web/` | Visualiseur web autonome (HTML/JS, zéro build) : même moteur porté en JavaScript, rendu 3D sur canvas, GA interactif dans le navigateur |
| `scripts/evolve-samples.mjs` | Régénère les génomes d'exemple évolués de `web/genomes/` |

## Le format de génome (JSON lisible)

```json
{
  "format": "morphogenesis.genome",
  "version": 1,
  "name": "ma-forme",
  "cellSpacing": 1.0,
  "genes": [
    { "direction": [1, 0, 0], "startIndex": 1, "divisions": 4 },
    { "direction": [0, 1, 0], "startIndex": 2, "divisions": 2 }
  ]
}
```

- `direction` : direction (normalisée à la lecture) dans laquelle la cellule
  qui lit ce gène crée sa fille.
- `startIndex` : index du premier gène que lira la cellule fille.
- `divisions` : nombre de divisions que pourra effectuer la cellule fille
  (0 = cellule différenciée, qui ne se divise plus).
- Forme abrégée acceptée à l'import : `[x, y, z, startIndex, divisions]`.

Les program counters rebouclent sur le génome (`index % longueur`), donc tout
index est valide.

## Règles de simulation (un cycle)

1. Chaque cellule vivante (dans l'ordre de création) ayant encore de
   l'énergie lit le gène situé à son program counter.
2. Elle crée une fille à `position + direction * cellSpacing`. La fille
   reçoit `startIndex` (program counter) et `divisions` (énergie).
3. La cellule mère passe au gène suivant et perd une unité d'énergie.
4. Une cellule créée n'agit qu'au cycle suivant. La simulation s'arrête après
   `maxCycles`, quand plus aucune cellule ne peut se diviser, ou au plafond
   de cellules.

La simulation est entièrement déterministe : un génome donné produit toujours
le même organisme.

## Fitness (comparaison à une forme cible)

La forme cible est échantillonnée en nuage de points déterministe. Le score est
la somme symétrique des distances moyennes au plus proche voisin :
`moyenne(cellule -> cible) + moyenne(cible -> cellule)`. 0 = forme parfaite.

## Algorithme génétique

Population de génomes de longueur fixe, élitisme, sélection par tournoi,
croisement en un point sur le tableau de gènes, mutation par gène (bruit
gaussien sur la direction, ou nouvel index de départ, ou nouveau nombre de
divisions). Tout est déterministe via une graine.

## Utilisation

### Moteur C# (.NET 8)

```bash
dotnet build Morphogenesis.sln
dotnet test  Morphogenesis.sln

# Développer un génome et exporter les cellules
dotnet run --project src/Morphogenesis.Console -- simulate --genome web/genomes/sphere-evolved.json --cycles 40 --out cells.json

# Évoluer vers une forme cible
dotnet run --project src/Morphogenesis.Console -- evolve --target sphere --size 3 --population 80 --generations 150 --out best-genome.json
```

### Visualiseur web (aucun build requis)

Ouvrir `web/index.html` dans un navigateur (fonctionne aussi sur Android, et
directement en `file://`). On y trouve :

- animation du développement cycle par cycle (lecture, pas à pas, reset) ;
- pivoter en glissant, zoomer à la molette ou en pinchant ;
- affichage de la forme cible (sphère / cube / cylindre) et fitness en direct ;
- import/export du génome en JSON ;
- lancement de l'algorithme génétique dans le navigateur, avec courbe de
  fitness, puis réutilisation du meilleur génome.

Tests du moteur JS : `node web/tests/engine.test.mjs`.

## État et limites connues

- Le code C# n'a pas pu être compilé dans l'environnement de création
  (pas de SDK .NET disponible) ; la logique est validée par le port JS et ses
  tests Node. Lancer `dotnet test` à la première ouverture.
- La fitness en force brute est en O(n·m) : rester raisonnable sur la
  population, les générations et le plafond de cellules.
- Les graines ne donnent pas les mêmes résultats entre le GA C# et le GA JS
  (générateurs aléatoires différents) ; le déterminisme est garanti par
  moteur, pas entre moteurs.
