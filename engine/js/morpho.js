/*
 * Morphogenesis web engine - core utilities shared by every module.
 * The scripts are plain (non-module) so index.html also works when opened
 * directly from disk (file://) on desktop and Android browsers.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};

    Morpho.Vec3 = {
        create: function (x, y, z) {
            return { x: x, y: y, z: z };
        },
        zero: function () {
            return { x: 0, y: 0, z: 0 };
        },
        unitX: function () {
            return { x: 1, y: 0, z: 0 };
        },
        add: function (a, b) {
            return { x: a.x + b.x, y: a.y + b.y, z: a.z + b.z };
        },
        scale: function (a, s) {
            return { x: a.x * s, y: a.y * s, z: a.z * s };
        },
        lengthSquared: function (a) {
            return a.x * a.x + a.y * a.y + a.z * a.z;
        },
        length: function (a) {
            return Math.sqrt(Morpho.Vec3.lengthSquared(a));
        },
        distance: function (a, b) {
            return Math.sqrt(Morpho.Vec3.distanceSquared(a, b));
        },
        distanceSquared: function (a, b) {
            var dx = a.x - b.x;
            var dy = a.y - b.y;
            var dz = a.z - b.z;
            return dx * dx + dy * dy + dz * dz;
        },
        normalize: function (a) {
            var length = Morpho.Vec3.length(a);
            if (length < 1e-12) {
                return { x: 0, y: 0, z: 0 };
            }
            return { x: a.x / length, y: a.y / length, z: a.z / length };
        }
    };

    /*
     * Deterministic PRNG (mulberry32). Same seed -> same evolution run.
     */
    Morpho.Rng = function (seed) {
        var state = seed >>> 0;
        this.next = function () {
            state = (state + 0x6D2B79F5) >>> 0;
            var t = state;
            t = Math.imul(t ^ (t >>> 15), t | 1);
            t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
            return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
        };
        this.range = function (maxExclusive) {
            return Math.floor(this.next() * maxExclusive);
        };
        this.gaussian = function (standardDeviation) {
            var u1 = 1 - this.next();
            var u2 = 1 - this.next();
            return Math.sqrt(-2 * Math.log(u1)) * Math.cos(2 * Math.PI * u2) * standardDeviation;
        };
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
