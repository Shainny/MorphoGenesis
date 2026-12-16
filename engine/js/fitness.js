/*
 * Target shapes (explicit point clouds) and symmetric nearest-neighbor
 * fitness - faithful port of Morphogenesis.Core.Evolution (C#).
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};
    var Vec3 = Morpho.Vec3;

    Morpho.TargetShapes = {};

    /*
     * A target given as an explicit point cloud (morphogenesis.target v1).
     * Points may be [x, y, z] arrays (JSON) or {x, y, z} objects; the stored
     * points are used as-is for every evaluation.
     */
    Morpho.TargetShapes.fromPoints = function (name, points) {
        var cloud = [];
        for (var i = 0; i < points.length; i++) {
            var point = points[i];
            if (Array.isArray(point)) {
                cloud.push(Vec3.create(point[0], point[1], point[2]));
            } else {
                cloud.push(Vec3.create(point.x, point.y, point.z));
            }
        }
        if (cloud.length === 0) {
            throw new Error('A target shape needs at least one point.');
        }
        return { name: name || 'custom', points: cloud };
    };

    /*
     * Rescales a target: every point is multiplied by the scale.
     * Sample files are normalized to [-1, 1]; the simulation scale is
     * applied on top of them (e.g. 10 gives an organism room to grow).
     */
    Morpho.TargetShapes.scaled = function (shape, scale) {
        var scaled = [];
        for (var i = 0; i < shape.points.length; i++) {
            scaled.push(Vec3.scale(shape.points[i], scale));
        }
        return { name: shape.name, points: scaled };
    };

    function meanNearestDistance(from, to) {
        var total = 0;
        for (var i = 0; i < from.length; i++) {
            var best = Infinity;
            var point = from[i];
            for (var j = 0; j < to.length; j++) {
                var distance = Vec3.distance(point, to[j]);
                if (distance < best) {
                    best = distance;
                }
            }
            total += best;
        }
        return total / from.length;
    }

    /*
     * 0 = perfect match, larger is worse.
     * score = mean(cell -> nearest target) + mean(target -> nearest cell)
     *
     * When the number of collision-blocked divisions of the development is
     * given, it adds a penalty so genomes whose lineages stop early (leaving
     * parts of the genome unexpressed) are pushed out of the population:
     *   score += penaltyWeight * blocked / (divisions + blocked)
     * where divisions = cells.length - 1 (each division creates one cell).
     * The weight defaults to blockedDivisionPenalty (0.8) and can be
     * overridden per call or through GaOptions.blockedDivisionPenalty.
     */
    Morpho.Fitness = {
        blockedDivisionPenalty: 0.8,
        unexpressedGenePenalty: 0.5,
        runawayGrowthPenalty: 1.0,
        evaluate: function (cells, targetPoints, blockedDivisions, penaltyWeight) {
            if (!cells || cells.length === 0 || !targetPoints || targetPoints.length === 0) {
                return Infinity;
            }
            var score = meanNearestDistance(cells, targetPoints) + meanNearestDistance(targetPoints, cells);
            var blocked = blockedDivisions || 0;
            var attempts = cells.length - 1 + blocked;
            if (attempts > 0) {
                var weight = typeof penaltyWeight === 'number' && isFinite(penaltyWeight)
                    ? penaltyWeight
                    : Morpho.Fitness.blockedDivisionPenalty;
                score += weight * blocked / attempts;
            }
            return score;
        },

        /*
         * Full score of a development result against a target, mirroring
         * Morphogenesis.Core.Evolution.Fitness: shape score plus the three
         * penalties (collision-blocked divisions, unexpressed genes never
         * read during the development, runaway growth that never stops on
         * its own). weights = { blockedDivisionPenalty,
         * unexpressedGenePenalty, runawayGrowthPenalty }, all optional.
         */
        evaluateDevelopment: function (development, genome, targetPoints, weights) {
            weights = weights || {};
            var cells = development.cells.map(function (cell) { return cell.position; });
            var score = Morpho.Fitness.evaluate(cells, targetPoints, development.blockedDivisions,
                typeof weights.blockedDivisionPenalty === 'number'
                    ? weights.blockedDivisionPenalty
                    : Morpho.Fitness.blockedDivisionPenalty);
            if (score === Infinity) {
                return score;
            }
            if (genome && genome.genes.length > 0) {
                var unexpressed = genome.genes.length - (development.expressedGenes || 0);
                score += (typeof weights.unexpressedGenePenalty === 'number'
                    ? weights.unexpressedGenePenalty
                    : Morpho.Fitness.unexpressedGenePenalty) * unexpressed / genome.genes.length;
            }
            if (!development.stoppedNaturally) {
                score += typeof weights.runawayGrowthPenalty === 'number'
                    ? weights.runawayGrowthPenalty
                    : Morpho.Fitness.runawayGrowthPenalty;
            }
            return score;
        }
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
