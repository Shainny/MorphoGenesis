/*
 * UI wiring for the web viewer: genome import/export, animated simulation,
 * target overlay and in-browser evolution.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};

    document.addEventListener('DOMContentLoaded', function () {
        var simulation = new Morpho.Simulation();
        var genome = Morpho.Genome.fromJson(Morpho.Samples.star.genome);
        var simState = Morpho.Simulation.initialState();
        var targetPoints = null;
        var playing = false;
        var playTimer = null;
        var evolveTimer = null;
        var runner = null;
        var engineMode = 'js';
        var remote = {
            development: null,
            displayCycle: 0,
            token: 0,
            error: false,
            evolution: { pollTimer: null, best: null }
        };
        var customTarget = null;

        var canvas = document.getElementById('viewport');
        var viewer = new Morpho.Viewer3D(canvas);
        var chart = document.getElementById('fitness-chart');

        var elements = {
            engineSelect: document.getElementById('engine-select'),
            engineInfo: document.getElementById('engine-info'),
            sampleSelect: document.getElementById('sample-select'),
            loadFile: document.getElementById('load-file'),
            saveGenome: document.getElementById('save-genome'),
            genomeInfo: document.getElementById('genome-info'),
            play: document.getElementById('play-btn'),
            step: document.getElementById('step-btn'),
            reset: document.getElementById('reset-btn'),
            cycles: document.getElementById('cycles-slider'),
            cyclesValue: document.getElementById('cycles-value'),
            cellsCount: document.getElementById('cells-count'),
            cycleCount: document.getElementById('cycle-count'),
            blockedCount: document.getElementById('blocked-count'),
            expressedCount: document.getElementById('expressed-count'),
            fitnessValue: document.getElementById('fitness-value'),
            targetSelect: document.getElementById('target-select'),
            targetScale: document.getElementById('target-scale'),
            targetFile: document.getElementById('target-file'),
            targetShow: document.getElementById('target-show'),
            evolveRun: document.getElementById('evolve-run'),
            evolveStop: document.getElementById('evolve-stop'),
            useBest: document.getElementById('use-best'),
            evolveProgress: document.getElementById('evolve-progress'),
            evolveBest: document.getElementById('evolve-best'),
            evolvePopulation: document.getElementById('evolve-population'),
            evolveGenerations: document.getElementById('evolve-generations'),
            evolveCycles: document.getElementById('evolve-cycles'),
            evolveGenes: document.getElementById('evolve-genes'),
            evolveMaxDivisions: document.getElementById('evolve-max-divisions'),
            evolveMutationRate: document.getElementById('evolve-mutation-rate'),
            evolveDirectionJitter: document.getElementById('evolve-direction-jitter'),
            evolveElites: document.getElementById('evolve-elites'),
            evolveTournament: document.getElementById('evolve-tournament'),
            evolveSeed: document.getElementById('evolve-seed'),
            evolveBlockedPenalty: document.getElementById('evolve-blocked-penalty'),
            evolveUnexpressedPenalty: document.getElementById('evolve-unexpressed-penalty'),
            evolveRunawayPenalty: document.getElementById('evolve-runaway-penalty')
        };

        function resizeCanvas() {
            canvas.width = canvas.clientWidth;
            canvas.height = canvas.clientHeight;
        }
        window.addEventListener('resize', resizeCanvas);
        resizeCanvas();

        /*
         * Target shapes: the select lists the sample targets from
         * samples/targets/ (with the generated viewer/js/targets.js as the
         * file:// fallback); "custom" holds a user-imported target JSON.
         * Target files are normalized to [-1, 1]; the scale input stretches
         * them to the simulation space (default 10).
         */
        function currentTarget() {
            if (!elements.targetShow.checked || elements.targetSelect.value === 'none') {
                return null;
            }
            if (elements.targetSelect.value === 'custom') {
                return customTarget;
            }
            var sample = Morpho.TargetSamples[elements.targetSelect.value];
            return sample ? { name: elements.targetSelect.value, points: sample.points } : null;
        }

        function parseScaleInput() {
            var value = parseFloat(elements.targetScale.value);
            return isFinite(value) && value > 0 ? value : 5;
        }

        function currentTargetPoints() {
            var target = currentTarget();
            if (!target) {
                return null;
            }
            var shape = Morpho.TargetShapes.fromPoints(target.name, target.points);
            var scale = parseScaleInput();
            return scale === 1 ? shape.points : Morpho.TargetShapes.scaled(shape, scale).points;
        }

        function maxCycles() {
            return parseInt(elements.cycles.value, 10);
        }

        function parseNumberInput(element, fallback) {
            var value = parseFloat(element.value);
            return isFinite(value) && value >= 0 ? value : fallback;
        }

        /* All three fitness penalty weights, as configured in the Evolution box. */
        function currentPenalties() {
            return {
                blockedDivisionPenalty: parseNumberInput(
                    elements.evolveBlockedPenalty, Morpho.Fitness.blockedDivisionPenalty),
                unexpressedGenePenalty: parseNumberInput(
                    elements.evolveUnexpressedPenalty, Morpho.Fitness.unexpressedGenePenalty),
                runawayGrowthPenalty: parseNumberInput(
                    elements.evolveRunawayPenalty, Morpho.Fitness.runawayGrowthPenalty)
            };
        }

        function evolveCycles() {
            var value = parseInt(elements.evolveCycles.value, 10);
            return isFinite(value) && value >= 1 ? value : 48;
        }

        function currentCells() {
            if (engineMode !== 'csharp') {
                return simState.cells;
            }
            if (!remote.development) {
                return [];
            }
            var shown = [];
            var cells = remote.development.cells;
            for (var i = 0; i < cells.length; i++) {
                if (cells[i].birthCycle <= remote.displayCycle) {
                    shown.push(cells[i]);
                }
            }
            return shown;
        }

        function refreshRemoteDevelopment() {
            if (engineMode !== 'csharp') {
                return;
            }
            var token = ++remote.token;
            var body = {
                genome: JSON.parse(Morpho.Genome.toJson(genome)),
                maxCycles: maxCycles(),
                maxCells: 8192,
                blockedDivisionPenalty: currentPenalties().blockedDivisionPenalty,
                unexpressedGenePenalty: currentPenalties().unexpressedGenePenalty,
                runawayGrowthPenalty: currentPenalties().runawayGrowthPenalty
            };
            var target = currentTarget();
            if (target) {
                body.target = {
                    name: target.name,
                    points: target.points,
                    scale: parseScaleInput()
                };
            }
            fetch('/api/simulate', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(body)
            })
                .then(function (response) {
                    if (!response.ok) {
                        throw new Error('HTTP ' + response.status);
                    }
                    return response.json();
                })
                .then(function (development) {
                    if (token !== remote.token) {
                        return;
                    }
                    development.cells = development.cells.map(function (cell) {
                        return {
                            position: { x: cell.x, y: cell.y, z: cell.z },
                            programCounter: cell.pc,
                            energy: cell.energy,
                            birthCycle: cell.cycle,
                            parentIndex: cell.parent
                        };
                    });
                    remote.development = development;
                    remote.error = false;
                    /*
                     * The fetched development is only a replay buffer: show
                     * cycle 0 (the root cell) and stay paused; play/step
                     * advance through the birth cycles, reset comes back to
                     * cycle 0.
                     */
                    remote.displayCycle = 0;
                    render();
                })
                .catch(function () {
                    if (token !== remote.token) {
                        return;
                    }
                    remote.development = null;
                    remote.error = true;
                    render();
                });
        }

        function detectServerEngine() {
            fetch('/api/engine-info')
                .then(function (response) {
                    if (!response.ok) {
                        throw new Error('HTTP ' + response.status);
                    }
                    return response.json();
                })
                .then(function (info) {
                    if (info && info.engine === 'csharp') {
                        var option = elements.engineSelect.querySelector('option[value="csharp"]');
                        if (option) {
                            option.disabled = false;
                        }
                        /* The server engine becomes the default when present. */
                        applyEngineMode('csharp');
                    }
                })
                .catch(function () {
                    /* file:// or plain static hosting: JS engine only. */
                });
        }

        function render() {
            viewer.render(currentCells(), targetPoints, genome.cellSpacing * 0.45);
            elements.cellsCount.textContent = String(currentCells().length);
            if (engineMode === 'csharp') {
                renderRemoteStats();
                return;
            }
            elements.cycleCount.textContent = String(simState.cycle);
            elements.blockedCount.textContent = String(simState.blocked || 0);
            var points = currentTargetPoints();
            if (points && simState.cells.length > 1) {
                var development = simulation.run(genome, { maxCycles: elements.cycles.value, maxCells: 8192 });
                elements.blockedCount.textContent = String(development.blockedDivisions);
                elements.expressedCount.textContent =
                    development.expressedGenes + '/' + genome.genes.length;
                elements.fitnessValue.textContent = Morpho.Fitness
                    .evaluateDevelopment(development, genome, points, currentPenalties())
                    .toFixed(3);
            } else {
                elements.expressedCount.textContent = '-';
                elements.fitnessValue.textContent = '-';
            }
        }

        function renderRemoteStats() {
            elements.cycleCount.textContent = String(remote.displayCycle);
            var development = remote.development;
            if (!development) {
                elements.blockedCount.textContent = '-';
                elements.expressedCount.textContent = '-';
                elements.fitnessValue.textContent = remote.error ? 'engine error' : '-';
                return;
            }
            elements.blockedCount.textContent = String(development.blockedDivisions);
            elements.expressedCount.textContent =
                development.expressedGenes + '/' + genome.genes.length;
            elements.fitnessValue.textContent = development.fitness == null
                ? '-'
                : Number(development.fitness).toFixed(3);
        }

        function updateGenomeInfo() {
            elements.genomeInfo.textContent = genome.name + ' - ' + genome.genes.length + ' genes';
            if (elements.sampleSelect.value !== 'file') {
                var sampleKeys = Object.keys(Morpho.Samples);
                for (var i = 0; i < sampleKeys.length; i++) {
                    if (Morpho.Samples[sampleKeys[i]].genome.name === genome.name) {
                        elements.sampleSelect.value = sampleKeys[i];
                        return;
                    }
                }
                elements.sampleSelect.value = 'custom';
            }
        }

        function resetSimulation() {
            stopPlaying();
            simState = Morpho.Simulation.initialState();
            targetPoints = currentTargetPoints();
            remote.displayCycle = 0;
            render();
            refreshRemoteDevelopment();
        }

        function stopPlaying() {
            playing = false;
            if (playTimer !== null) {
                clearInterval(playTimer);
                playTimer = null;
            }
            elements.play.textContent = 'Play';
        }

        function startPlaying() {
            if (playing) {
                return;
            }
            playing = true;
            elements.play.textContent = 'Pause';
            playTimer = setInterval(tick, 40);
        }

        function tick() {
            if (engineMode === 'csharp') {
                var limit = remote.development
                    ? Math.min(remote.development.cyclesRun, maxCycles())
                    : 0;
                if (remote.displayCycle < limit) {
                    remote.displayCycle += 1;
                } else {
                    stopPlaying();
                }
                render();
                return;
            }
            var grew = simulation.step(genome, simState, 8192);
            if (!grew || simState.cycle >= maxCycles()) {
                stopPlaying();
            }
            render();
        }

        elements.play.addEventListener('click', function () {
            if (playing) {
                stopPlaying();
                return;
            }
            startPlaying();
        });
        elements.step.addEventListener('click', function () {
            stopPlaying();
            tick();
        });
        elements.reset.addEventListener('click', resetSimulation);
        elements.cycles.addEventListener('input', function () {
            elements.cyclesValue.textContent = elements.cycles.value;
            if (!playing && engineMode !== 'csharp') {
                render();
            }
        });
        elements.cycles.addEventListener('change', function () {
            if (engineMode === 'csharp') {
                refreshRemoteDevelopment();
            }
        });
        elements.evolveBlockedPenalty.addEventListener('change', function () {
            if (engineMode === 'csharp') {
                refreshRemoteDevelopment();
            }
        });
        elements.evolveUnexpressedPenalty.addEventListener('change', function () {
            if (engineMode === 'csharp') {
                refreshRemoteDevelopment();
            }
        });
        elements.evolveRunawayPenalty.addEventListener('change', function () {
            if (engineMode === 'csharp') {
                refreshRemoteDevelopment();
            }
        });

        /*
         * Engine switching: shared by the select listener and the automatic
         * C# detection (which makes the server engine the default when the
         * viewer is served by `serve`).
         */
        function applyEngineMode(mode) {
            var previousMode = engineMode;
            engineMode = mode;
            elements.engineSelect.value = mode;
            remote.development = null;
            remote.error = false;
            remote.displayCycle = 0;
            stopPlaying();
            if (previousMode === 'csharp' && engineMode !== 'csharp') {
                stopRemotePolling();
                remote.evolution.best = null;
                fetch('/api/evolution/stop', { method: 'POST' });
                elements.evolveRun.disabled = false;
                elements.evolveStop.disabled = true;
                elements.useBest.disabled = !runner;
                elements.evolveProgress.textContent = 'ready';
                elements.evolveBest.textContent = '-';
            }
            elements.engineInfo.textContent = engineMode === 'csharp'
                ? 'C# engine - development and evolution served by the server API'
                : 'in-browser JS engine';
            if (engineMode === 'csharp') {
                refreshRemoteDevelopment();
            } else {
                render();
            }
        }

        elements.engineSelect.addEventListener('change', function () {
            applyEngineMode(elements.engineSelect.value);
        });
        viewer.onUserMove = function () {
            render();
        };

        elements.targetSelect.addEventListener('change', resetSimulation);
        elements.targetScale.addEventListener('change', resetSimulation);
        elements.targetShow.addEventListener('change', resetSimulation);

        elements.targetFile.addEventListener('change', function () {
            var file = elements.targetFile.files[0];
            if (!file) {
                return;
            }
            var reader = new FileReader();
            reader.onload = function () {
                try {
                    var object = JSON.parse(reader.result);
                    if (!Array.isArray(object.points) || object.points.length === 0) {
                        throw new Error('no "points" array');
                    }
                    customTarget = { name: object.name || 'custom', points: object.points };
                    elements.targetSelect.value = 'custom';
                    resetSimulation();
                } catch (error) {
                    alert('Invalid target: ' + error.message);
                }
            };
            reader.readAsText(file);
        });

        /*
         * The "Custom" entry of the genome select reflects what is shown:
         * plain "Custom" after picking it, "Custom (imported)" for a JSON
         * file import and "Custom (generated)" for a genome produced by the
         * genetic algorithm ("Use best").
         */
        function setCustomGenomeLabel(suffix) {
            var option = elements.sampleSelect.querySelector('option[value="custom"]');
            if (option) {
                option.textContent = suffix ? 'Custom (' + suffix + ')' : 'Custom';
            }
        }

        function loadGenomeObject(object, source) {
            genome = Morpho.Genome.fromJson(object);
            elements.sampleSelect.value = 'custom';
            setCustomGenomeLabel(
                source === 'generated' ? 'generated'
                    : source === 'imported' ? 'imported'
                        : '');
            resetSimulation();
            updateGenomeInfo();
        }

        /*
         * Sample genomes live in ../samples/genomes/ (one JSON file per
         * genome, listed in samples/genomes/manifest.json). They are fetched
         * live when the viewer is served over HTTP; viewer/js/samples.js is
         * a generated embedded fallback used when fetch() is unavailable
         * (file://).
         */
        function fetchSamples() {
            return fetch('../samples/genomes/manifest.json')
                .then(function (response) {
                    if (!response.ok) {
                        throw new Error('manifest HTTP ' + response.status);
                    }
                    return response.json();
                })
                .then(function (manifest) {
                    return Promise.all(manifest.samples.map(function (entry) {
                        return fetch('../samples/genomes/' + entry.file)
                            .then(function (response) {
                                if (!response.ok) {
                                    throw new Error(entry.file + ' HTTP ' + response.status);
                                }
                                return response.json();
                            })
                            .then(function (genomeObject) {
                                return { name: entry.name, label: entry.label, genome: genomeObject };
                            });
                    }));
                })
                .then(function (entries) {
                    Morpho.Samples = {};
                    entries.forEach(function (entry) {
                        Morpho.Samples[entry.name] = { label: entry.label, genome: entry.genome };
                    });
                });
        }

        /*
         * Sample target shapes live in ../samples/targets/ (one normalized
         * morphogenesis.target v1 JSON per shape, listed in manifest.json);
         * viewer/js/targets.js is the generated embedded fallback used from
         * file://. Both provide Morpho.TargetSamples entries {label, points}.
         */
        function fetchTargets() {
            return fetch('../samples/targets/manifest.json')
                .then(function (response) {
                    if (!response.ok) {
                        throw new Error('manifest HTTP ' + response.status);
                    }
                    return response.json();
                })
                .then(function (manifest) {
                    return Promise.all(manifest.targets.map(function (entry) {
                        return fetch('../samples/targets/' + entry.file)
                            .then(function (response) {
                                if (!response.ok) {
                                    throw new Error(entry.file + ' HTTP ' + response.status);
                                }
                                return response.json();
                            })
                            .then(function (targetObject) {
                                return { name: entry.name, label: entry.label, points: targetObject.points };
                            });
                    }));
                })
                .then(function (entries) {
                    Morpho.TargetSamples = {};
                    entries.forEach(function (entry) {
                        Morpho.TargetSamples[entry.name] = { label: entry.label, points: entry.points };
                    });
                });
        }

        function populateTargetSelect() {
            var selector = elements.targetSelect;
            var selected = selector.value;
            while (selector.firstChild) {
                selector.removeChild(selector.firstChild);
            }
            var noneOption = document.createElement('option');
            noneOption.value = 'none';
            noneOption.textContent = 'None';
            selector.appendChild(noneOption);
            Object.keys(Morpho.TargetSamples).forEach(function (key) {
                var option = document.createElement('option');
                option.value = key;
                option.textContent = Morpho.TargetSamples[key].label;
                selector.appendChild(option);
            });
            var customOption = document.createElement('option');
            customOption.value = 'custom';
            customOption.textContent = 'Custom (imported)';
            selector.appendChild(customOption);
            var hasSelection = Object.prototype.hasOwnProperty.call(Morpho.TargetSamples, selected);
            selector.value = hasSelection ? selected : 'none';
        }

        function populateSampleSelect() {
            while (elements.sampleSelect.firstChild) {
                elements.sampleSelect.removeChild(elements.sampleSelect.firstChild);
            }
            Object.keys(Morpho.Samples).forEach(function (key) {
                var option = document.createElement('option');
                option.value = key;
                option.textContent = Morpho.Samples[key].label;
                elements.sampleSelect.appendChild(option);
            });
            var customOption = document.createElement('option');
            customOption.value = 'custom';
            customOption.textContent = 'Custom';
            elements.sampleSelect.appendChild(customOption);
            elements.sampleSelect.value = 'star';
        }

        fetchSamples()
            .catch(function () {
                /* keep the embedded fallback shipped in viewer/js/samples.js */
            })
            .then(populateSampleSelect);

        fetchTargets()
            .catch(function () {
                /* keep the embedded fallback shipped in viewer/js/targets.js */
            })
            .then(populateTargetSelect);

        elements.sampleSelect.addEventListener('change', function () {
            var sample = Morpho.Samples[elements.sampleSelect.value];
            if (sample) {
                setCustomGenomeLabel('');
                loadGenomeObject(sample.genome);
            }
        });

        elements.loadFile.addEventListener('change', function () {
            var file = elements.loadFile.files[0];
            if (!file) {
                return;
            }
            var reader = new FileReader();
            reader.onload = function () {
                try {
                    loadGenomeObject(JSON.parse(reader.result), 'imported');
                } catch (error) {
                    alert('Invalid genome: ' + error.message);
                }
            };
            reader.readAsText(file);
        });

        elements.saveGenome.addEventListener('click', function () {
            var blob = new Blob([Morpho.Genome.toJson(genome)], { type: 'application/json' });
            var link = document.createElement('a');
            link.href = URL.createObjectURL(blob);
            link.download = genome.name + '.json';
            link.click();
            URL.revokeObjectURL(link.href);
        });

        function drawChart(history) {
            if (!history || history.length < 2) {
                return;
            }
            var ctx = chart.getContext('2d');
            ctx.fillStyle = '#161a22';
            ctx.fillRect(0, 0, chart.width, chart.height);
            var min = Math.min.apply(null, history);
            var max = Math.max.apply(null, history);
            var span = Math.max(max - min, 1e-9);
            ctx.strokeStyle = '#4fc3f7';
            ctx.lineWidth = 1.5;
            ctx.beginPath();
            for (var i = 0; i < history.length; i++) {
                var x = (i / (history.length - 1)) * (chart.width - 8) + 4;
                var y = chart.height - 6 - ((history[i] - min) / span) * (chart.height - 12);
                if (i === 0) {
                    ctx.moveTo(x, y);
                } else {
                    ctx.lineTo(x, y);
                }
            }
            ctx.stroke();
            ctx.fillStyle = '#8a93a6';
            ctx.font = '10px sans-serif';
            ctx.fillText('fitness ' + min.toFixed(3), 6, 12);
        }

        function stopEvolution() {
            if (evolveTimer !== null) {
                clearInterval(evolveTimer);
                evolveTimer = null;
            }
            elements.evolveRun.disabled = false;
            elements.evolveStop.disabled = true;
        }

        /*
         * Remote evolution: the server runs its genetic algorithm on a
         * background thread; the viewer sends start/stop commands and polls
         * /api/evolution/status for per-generation progress.
         */
        /*
         * Full set of GA options from the Evolution panel, shared by the JS
         * in-browser runner and the remote /api/evolution/start request.
         */
        function evolveOptions() {
            return {
                maxDivisions: parseInt(elements.evolveMaxDivisions.value, 10) || 0,
                mutationRate: parseFloat(elements.evolveMutationRate.value) || 0,
                directionPerturbation: parseFloat(elements.evolveDirectionJitter.value) || 0,
                eliteCount: parseInt(elements.evolveElites.value, 10) || 0,
                tournamentSize: parseInt(elements.evolveTournament.value, 10) || 3
                /* maxCells is intentionally not exposed: the GA cell budget
                 * is computed from the target scale; maxCells only stays an
                 * internal floor in the engines. */
            };
        }

        function startRemoteEvolution() {
            stopEvolution();
            stopPlaying();
            var target = currentTarget();
            var body = {
                target: {
                    name: target.name,
                    points: target.points,
                    scale: parseScaleInput()
                },
                populationSize: parseInt(elements.evolvePopulation.value, 10) || 100,
                generations: parseInt(elements.evolveGenerations.value, 10) || 150,
                maxCycles: evolveCycles(),
                genomeLength: parseInt(elements.evolveGenes.value, 10) || 24,
                seed: parseInt(elements.evolveSeed.value, 10) || 1234,
                maxDivisions: evolveOptions().maxDivisions,
                mutationRate: evolveOptions().mutationRate,
                directionPerturbation: evolveOptions().directionPerturbation,
                eliteCount: evolveOptions().eliteCount,
                tournamentSize: evolveOptions().tournamentSize,
                blockedDivisionPenalty: currentPenalties().blockedDivisionPenalty,
                unexpressedGenePenalty: currentPenalties().unexpressedGenePenalty,
                runawayGrowthPenalty: currentPenalties().runawayGrowthPenalty
            };
            fetch('/api/evolution/start', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(body)
            })
                .then(function (response) {
                    if (!response.ok) {
                        return response.text().then(function (text) {
                            throw new Error(text);
                        });
                    }
                    elements.evolveRun.disabled = true;
                    elements.evolveStop.disabled = false;
                    elements.useBest.disabled = true;
                    remote.evolution.best = null;
                    elements.evolveProgress.textContent = 'generation 0 / ' + body.generations;
                    elements.evolveBest.textContent = '-';
                    startRemotePolling();
                })
                .catch(function (error) {
                    alert('Evolution start failed: ' + error.message);
                });
        }

        function startRemotePolling() {
            stopRemotePolling();
            remote.evolution.pollTimer = setInterval(function () {
                fetch('/api/evolution/status')
                    .then(function (response) {
                        if (!response.ok) {
                            throw new Error('HTTP ' + response.status);
                        }
                        return response.json();
                    })
                    .then(renderRemoteEvolution)
                    .catch(function () {
                        stopRemotePolling();
                        elements.evolveRun.disabled = false;
                        elements.evolveStop.disabled = true;
                    });
            }, 150);
        }

        function stopRemotePolling() {
            if (remote.evolution.pollTimer !== null) {
                clearInterval(remote.evolution.pollTimer);
                remote.evolution.pollTimer = null;
            }
        }

        function renderRemoteEvolution(status) {
            elements.evolveProgress.textContent =
                'generation ' + status.generation + ' / ' + status.totalGenerations;
            elements.evolveBest.textContent = status.bestFitness == null
                ? '-'
                : Number(status.bestFitness).toFixed(4);
            drawChart(status.history);
            if (status.status !== 'running') {
                stopRemotePolling();
                elements.evolveRun.disabled = false;
                elements.evolveStop.disabled = true;
                if (status.bestGenome) {
                    remote.evolution.best = status.bestGenome;
                    elements.useBest.disabled = false;
                }
            }
        }

        elements.evolveRun.addEventListener('click', function () {
            var target = currentTarget();
            if (!target) {
                alert('Pick a target shape first (check the "Show target" box).');
                return;
            }
            if (engineMode === 'csharp') {
                startRemoteEvolution();
                return;
            }
            stopEvolution();
            stopPlaying();
            var options = Morpho.GaOptions();
            options.populationSize = parseInt(elements.evolvePopulation.value, 10) || 100;
            options.generations = parseInt(elements.evolveGenerations.value, 10) || 150;
            options.maxCycles = evolveCycles();
            options.genomeLength = parseInt(elements.evolveGenes.value, 10) || 24;
            options.seed = parseInt(elements.evolveSeed.value, 10) || 1234;
            var numbers = evolveOptions();
            options.maxDivisions = numbers.maxDivisions;
            options.mutationRate = numbers.mutationRate;
            options.directionPerturbation = numbers.directionPerturbation;
            options.eliteCount = numbers.eliteCount;
            options.tournamentSize = numbers.tournamentSize;
            /* options.maxCells keeps the JS GaOptions default (floor); the
             * cell budget is computed from the target scale. */
            var penalties = currentPenalties();
            options.blockedDivisionPenalty = penalties.blockedDivisionPenalty;
            options.unexpressedGenePenalty = penalties.unexpressedGenePenalty;
            options.runawayGrowthPenalty = penalties.runawayGrowthPenalty;
            var targetShape = Morpho.TargetShapes.fromPoints(target.name, target.points);
            var scale = parseScaleInput();
            runner = new Morpho.GaRunner(
                scale === 1 ? targetShape : Morpho.TargetShapes.scaled(targetShape, scale),
                options);
            elements.evolveRun.disabled = true;
            elements.evolveStop.disabled = false;
            elements.useBest.disabled = false;
            evolveTimer = setInterval(function () {
                for (var i = 0; i < 2 && !runner.done(); i++) {
                    runner.step();
                }
                elements.evolveProgress.textContent =
                    'generation ' + runner.generation() + ' / ' + runner.totalGenerations();
                elements.evolveBest.textContent = runner.best().fitness.toFixed(4);
                drawChart(runner.history);
                if (runner.done()) {
                    stopEvolution();
                }
            }, 30);
        });

        elements.evolveStop.addEventListener('click', function () {
            if (engineMode === 'csharp') {
                elements.evolveStop.disabled = true;
                fetch('/api/evolution/stop', { method: 'POST' });
                return;
            }
            stopEvolution();
        });

        elements.useBest.addEventListener('click', function () {
            if (engineMode === 'csharp') {
                if (remote.evolution.best) {
                    loadGenomeObject(remote.evolution.best, 'generated');
                }
                return;
            }
            if (!runner) {
                return;
            }
            loadGenomeObject(JSON.parse(Morpho.Genome.toJson(runner.best().genome)), 'generated');
        });

        updateGenomeInfo();
        render();
        detectServerEngine();
        (function frame() {
            viewer.render(currentCells(), targetPoints, genome.cellSpacing * 0.45);
            requestAnimationFrame(frame);
        })();
    });
})(typeof globalThis !== 'undefined' ? globalThis : this);
