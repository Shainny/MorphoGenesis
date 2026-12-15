/*
 * Deterministic development engine - faithful port of
 * Morphogenesis.Core.Simulations (C#). See that module for the exact rules.
 *
 * Collision rule: a division whose target position already hosts (or closely
 * approaches) another cell is cancelled, and the dividing cell loses all its
 * remaining energy. Divisions are processed in creation order and children
 * become obstacles immediately, so development stays deterministic.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};
    var Vec3 = Morpho.Vec3;

    var COLLISION_RADIUS_RATIO = 0.5;

    function createOccupancyGrid(spacing) {
        return {
            spacing: spacing,
            minDistanceSquared: spacing * COLLISION_RADIUS_RATIO * spacing * COLLISION_RADIUS_RATIO,
            buckets: new Map()
        };
    }

    function bucketKey(grid, position) {
        return Math.floor(position.x / grid.spacing) + ',' +
            Math.floor(position.y / grid.spacing) + ',' +
            Math.floor(position.z / grid.spacing);
    }

    function gridAdd(grid, position) {
        var key = bucketKey(grid, position);
        var bucket = grid.buckets.get(key);
        if (!bucket) {
            bucket = [];
            grid.buckets.set(key, bucket);
        }
        bucket.push(position);
    }

    function gridOccupied(grid, position) {
        var cx = Math.floor(position.x / grid.spacing);
        var cy = Math.floor(position.y / grid.spacing);
        var cz = Math.floor(position.z / grid.spacing);
        for (var dx = -1; dx <= 1; dx++) {
            for (var dy = -1; dy <= 1; dy++) {
                for (var dz = -1; dz <= 1; dz++) {
                    var bucket = grid.buckets.get((cx + dx) + ',' + (cy + dy) + ',' + (cz + dz));
                    if (!bucket) {
                        continue;
                    }
                    for (var i = 0; i < bucket.length; i++) {
                        if (Vec3.distanceSquared(bucket[i], position) < grid.minDistanceSquared) {
                            return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    Morpho.Simulation = function () {
    };

    /*
     * Runs a full development and returns
     * { cells: [{position, programCounter, energy, birthCycle, parentIndex}],
     *   cyclesRun, hitCellLimit, blockedDivisions, readGenes, expressedGenes,
     *   stoppedNaturally }.
     */
    Morpho.Simulation.prototype.run = function (genome, options) {
        options = options || {};
        var maxCycles = options.maxCycles || 48;
        var maxCells = options.maxCells || 4096;
        genome.validate();

        var cells = [{
            position: Vec3.zero(),
            programCounter: 0,
            energy: 1,
            birthCycle: 0,
            parentIndex: -1
        }];
        var occupancy = createOccupancyGrid(genome.cellSpacing);
        gridAdd(occupancy, cells[0].position);
        var readGenes = new Array(genome.genes.length);
        for (var g = 0; g < readGenes.length; g++) {
            readGenes[g] = false;
        }
        var hitCellLimit = false;
        var blockedDivisions = 0;
        var cycle;
        for (cycle = 0; cycle < maxCycles; cycle++) {
            var count = cells.length;
            var anyDivision = false;
            for (var i = 0; i < count; i++) {
                var cell = cells[i];
                if (cell.energy <= 0) {
                    continue;
                }
                if (cells.length >= maxCells) {
                    hitCellLimit = true;
                    break;
                }
                var gene = genome.geneAt(cell.programCounter);
                readGenes[cell.programCounter] = true;
                var direction = gene.direction;
                if (Vec3.lengthSquared(direction) < 1e-12) {
                    direction = Vec3.unitX();
                } else {
                    direction = Vec3.normalize(direction);
                }
                var childPosition = Vec3.add(cell.position, Vec3.scale(direction, genome.cellSpacing));
                if (gridOccupied(occupancy, childPosition)) {
                    cell.energy = 0;
                    blockedDivisions += 1;
                    continue;
                }
                gridAdd(occupancy, childPosition);
                cells.push({
                    position: childPosition,
                    programCounter: gene.startIndex,
                    energy: gene.divisions,
                    birthCycle: cycle + 1,
                    parentIndex: i
                });
                cell.programCounter = genome.wrap(cell.programCounter + 1);
                cell.energy -= 1;
                anyDivision = true;
            }
            if (!anyDivision) {
                break;
            }
        }
        var expressedGenes = 0;
        for (var r = 0; r < readGenes.length; r++) {
            if (readGenes[r]) {
                expressedGenes += 1;
            }
        }
        return {
            cells: cells,
            cyclesRun: cycle,
            hitCellLimit: hitCellLimit,
            blockedDivisions: blockedDivisions,
            readGenes: readGenes,
            expressedGenes: expressedGenes,
            stoppedNaturally: !hitCellLimit && cycle < maxCycles
        };
    };

    /*
     * Incremental variant used by the viewer for smooth animation.
     * state = { cells, cycle, occupancy } and is advanced one cycle per call.
     * Returns false when growth is over.
     */
    Morpho.Simulation.prototype.step = function (genome, state, maxCells) {
        if (!state.occupancy) {
            state.occupancy = createOccupancyGrid(genome.cellSpacing);
            for (var s = 0; s < state.cells.length; s++) {
                gridAdd(state.occupancy, state.cells[s].position);
            }
        }
        var cells = state.cells;
        var count = cells.length;
        var anyDivision = false;
        for (var i = 0; i < count; i++) {
            var cell = cells[i];
            if (cell.energy <= 0) {
                continue;
            }
            if (cells.length >= maxCells) {
                return false;
            }
            var gene = genome.geneAt(cell.programCounter);
            var direction = gene.direction;
            if (Vec3.lengthSquared(direction) < 1e-12) {
                direction = Vec3.unitX();
            } else {
                direction = Vec3.normalize(direction);
            }
            var childPosition = Vec3.add(cell.position, Vec3.scale(direction, genome.cellSpacing));
            if (gridOccupied(state.occupancy, childPosition)) {
                cell.energy = 0;
                state.blocked = (state.blocked || 0) + 1;
                continue;
            }
            gridAdd(state.occupancy, childPosition);
            cells.push({
                position: childPosition,
                programCounter: gene.startIndex,
                energy: gene.divisions,
                birthCycle: state.cycle + 1,
                parentIndex: i
            });
            cell.programCounter = genome.wrap(cell.programCounter + 1);
            cell.energy -= 1;
            anyDivision = true;
        }
        state.cycle += 1;
        return anyDivision;
    };

    Morpho.Simulation.initialState = function () {
        return {
            cells: [{
                position: Vec3.zero(),
                programCounter: 0,
                energy: 1,
                birthCycle: 0,
                parentIndex: -1
            }],
            cycle: 0,
            blocked: 0,
            occupancy: null
        };
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
