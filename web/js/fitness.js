/*
 * Target shapes (deterministic point clouds) and symmetric nearest-neighbor
 * fitness - faithful port of Morphogenesis.Core.Evolution (C#).
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};
    var Vec3 = Morpho.Vec3;

    function goldenSpiralSurface(radius, count, yScale) {
        var points = [];
        var goldenAngle = Math.PI * (3 - Math.sqrt(5));
        for (var i = 0; i < count; i++) {
            var t = count === 1 ? 0.5 : i / (count - 1);
            var y = (t - 0.5) * yScale * 2;
            var radiusAtY = Math.sqrt(Math.max(0, 1 - (y / yScale) * (y / yScale)));
            var theta = goldenAngle * i;
            points.push(Vec3.create(
                Math.cos(theta) * radiusAtY * radius,
                y,
                Math.sin(theta) * radiusAtY * radius));
        }
        return points;
    }

    Morpho.TargetShapes = {
        sphere: function (radius) {
            return {
                name: 'sphere',
                samplePoints: function (count) {
                    var points = [];
                    var goldenAngle = Math.PI * (3 - Math.sqrt(5));
                    for (var i = 0; i < count; i++) {
                        var y = count === 1 ? 0 : 1 - (2 * i) / (count - 1);
                        var radiusAtY = Math.sqrt(Math.max(0, 1 - y * y));
                        var theta = goldenAngle * i;
                        points.push(Vec3.create(
                            Math.cos(theta) * radiusAtY * radius,
                            y * radius,
                            Math.sin(theta) * radiusAtY * radius));
                    }
                    return points;
                }
            };
        },
        cylinder: function (radius, height) {
            return {
                name: 'cylinder',
                samplePoints: function (count) {
                    return goldenSpiralSurface(radius, count, height / 2);
                }
            };
        },
        box: function (size) {
            var rng = new Morpho.Rng(12345);
            return {
                name: 'box',
                samplePoints: function (count) {
                    var points = [];
                    var half = size / 2;
                    for (var i = 0; i < count; i++) {
                        var face = i % 6;
                        var u = (rng.next() - 0.5) * size;
                        var v = (rng.next() - 0.5) * size;
                        if (face === 0) {
                            points.push(Vec3.create(u, v, half));
                        } else if (face === 1) {
                            points.push(Vec3.create(u, v, -half));
                        } else if (face === 2) {
                            points.push(Vec3.create(u, half, v));
                        } else if (face === 3) {
                            points.push(Vec3.create(u, -half, v));
                        } else if (face === 4) {
                            points.push(Vec3.create(half, u, v));
                        } else {
                            points.push(Vec3.create(-half, u, v));
                        }
                    }
                    return points;
                }
            };
        }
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
        }
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
