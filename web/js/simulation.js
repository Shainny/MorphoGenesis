/*
 * Deterministic development engine - faithful port of
 * Morphogenesis.Core.Simulation (C#). See that module for the exact rules.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};
    var Vec3 = Morpho.Vec3;

    Morpho.Simulation = function () {
    };

    /*
     * Runs a full development and returns
     * { cells: [{position, programCounter, energy, birthCycle, parentIndex}],
     *   cyclesRun, hitCellLimit }.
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
        var hitCellLimit = false;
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
                var direction = gene.direction;
                if (Vec3.lengthSquared(direction) < 1e-12) {
                    direction = Vec3.unitX();
                } else {
                    direction = Vec3.normalize(direction);
                }
                cells.push({
                    position: Vec3.add(cell.position, Vec3.scale(direction, genome.cellSpacing)),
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
        return { cells: cells, cyclesRun: cycle, hitCellLimit: hitCellLimit };
    };

    /*
     * Incremental variant used by the viewer for smooth animation.
     * state = { cells, cycle } and is advanced one cycle per call.
     * Returns false when growth is over.
     */
    Morpho.Simulation.prototype.step = function (genome, state, maxCells) {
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
            cells.push({
                position: Vec3.add(cell.position, Vec3.scale(direction, genome.cellSpacing)),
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
            cycle: 0
        };
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
