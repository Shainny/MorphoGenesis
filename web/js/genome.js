/*
 * Genome model and human readable JSON import/export.
 * The JSON schema mirrors Morphogenesis.Core (C#):
 * {
 *   "format": "morphogenesis.genome",
 *   "version": 1,
 *   "name": "sphere",
 *   "cellSpacing": 1.0,
 *   "genes": [ { "direction": [1, 0, 0], "startIndex": 1, "divisions": 4 } ]
 * }
 * A terse array form [x, y, z, startIndex, divisions] is also accepted.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};
    var Vec3 = Morpho.Vec3;

    Morpho.Gene = function (direction, startIndex, divisions) {
        this.direction = Vec3.create(direction.x, direction.y, direction.z);
        this.startIndex = startIndex;
        this.divisions = divisions;
    };

    Morpho.Genome = function (name, cellSpacing, genes) {
        this.name = name || 'unnamed';
        this.cellSpacing = cellSpacing > 0 ? cellSpacing : 1.0;
        this.genes = genes || [];
    };

    Morpho.Genome.prototype.wrap = function (index) {
        var count = this.genes.length;
        return ((index % count) + count) % count;
    };

    Morpho.Genome.prototype.geneAt = function (index) {
        return this.genes[this.wrap(index)];
    };

    Morpho.Genome.prototype.clone = function () {
        var genes = this.genes.map(function (gene) {
            return new Morpho.Gene(gene.direction, gene.startIndex, gene.divisions);
        });
        return new Morpho.Genome(this.name, this.cellSpacing, genes);
    };

    Morpho.Genome.prototype.validate = function () {
        if (!this.genes || this.genes.length === 0) {
            throw new Error('Un génome doit contenir au moins un gène.');
        }
        for (var i = 0; i < this.genes.length; i++) {
            var gene = this.genes[i];
            if (gene.divisions < 0) {
                throw new Error('Le gène ' + i + ' a un nombre de divisions négatif.');
            }
            if (gene.startIndex < 0) {
                throw new Error('Le gène ' + i + ' a un index de départ négatif.');
            }
        }
        return this;
    };

    Morpho.Genome.fromJson = function (json) {
        var data = typeof json === 'string' ? JSON.parse(json) : json;
        if (!data || !Array.isArray(data.genes) || data.genes.length === 0) {
            throw new Error('Génome JSON invalide : aucun gène.');
        }
        var genes = data.genes.map(function (raw) {
            var direction;
            var startIndex;
            var divisions;
            if (Array.isArray(raw)) {
                direction = Vec3.create(raw[0], raw[1], raw[2]);
                startIndex = raw.length > 3 ? raw[3] : 0;
                divisions = raw.length > 4 ? raw[4] : 1;
            } else {
                var d = raw.direction || [1, 0, 0];
                if (Array.isArray(d)) {
                    direction = Vec3.create(d[0], d[1], d[2]);
                } else {
                    direction = Vec3.create(d.x, d.y, d.z);
                }
                startIndex = typeof raw.startIndex === 'number' ? raw.startIndex : 0;
                divisions = typeof raw.divisions === 'number' ? raw.divisions : 1;
            }
            return new Morpho.Gene(direction, startIndex, divisions);
        });
        var genome = new Morpho.Genome(data.name, data.cellSpacing, genes);
        return genome.validate();
    };

    Morpho.Genome.toJson = function (genome) {
        return JSON.stringify({
            format: 'morphogenesis.genome',
            version: 1,
            name: genome.name,
            cellSpacing: genome.cellSpacing,
            genes: genome.genes.map(function (gene) {
                return {
                    direction: [gene.direction.x, gene.direction.y, gene.direction.z],
                    startIndex: gene.startIndex,
                    divisions: gene.divisions
                };
            })
        }, null, 2);
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
