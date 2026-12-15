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
            targetShape: document.getElementById('target-shape'),
            targetSize: document.getElementById('target-size'),
            targetShow: document.getElementById('target-show'),
            evolveRun: document.getElementById('evolve-run'),
            evolveStop: document.getElementById('evolve-stop'),
            useBest: document.getElementById('use-best'),
            evolveProgress: document.getElementById('evolve-progress'),
            evolveBest: document.getElementById('evolve-best'),
            evolvePopulation: document.getElementById('evolve-population'),
            evolveGenerations: document.getElementById('evolve-generations'),
            evolveGenes: document.getElementById('evolve-genes'),
            evolveSeed: document.getElementById('evolve-seed'),
            evolveBlockedPenalty: document.getElementById('evolve-blocked-penalty')
        };

        function resizeCanvas() {
            canvas.width = canvas.clientWidth;
            canvas.height = canvas.clientHeight;
        }
        window.addEventListener('resize', resizeCanvas);
        resizeCanvas();

        function currentTarget() {
            var shape = elements.targetShape.value;
            var size = parseFloat(elements.targetSize.value);
            if (!elements.targetShow.checked || shape === 'none' || !isFinite(size) || size <= 0) {
                return null;
            }
            if (shape === 'sphere') {
                return Morpho.TargetShapes.sphere(size);
            }
            if (shape === 'box') {
                return Morpho.TargetShapes.box(size);
            }
            return Morpho.TargetShapes.cylinder(size, size);
        }

        function currentTargetPoints() {
            var target = currentTarget();
            return target ? target.samplePoints(350) : null;
        }

        function maxCycles() {
            return parseInt(elements.cycles.value, 10);
        }

        function parsePenaltyInput() {
            var value = parseFloat(elements.evolveBlockedPenalty.value);
            return isFinite(value) && value >= 0 ? value : Morpho.Fitness.blockedDivisionPenalty;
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
                blockedDivisionPenalty: parsePenaltyInput()
            };
            var target = currentTarget();
            if (target) {
                body.target = {
                    shape: elements.targetShape.value,
                    size: parseFloat(elements.targetSize.value),
                    points: 150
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
                    remote.displayCycle = Math.min(development.cyclesRun, maxCycles());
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
                        elements.engineInfo.textContent =
                            'C# engine available - select it to develop with the server';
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
            var target = currentTarget();
            if (target && simState.cells.length > 1) {
                var points = target.samplePoints(150);
                var development = simulation.run(genome, { maxCycles: elements.cycles.value, maxCells: 8192 });
                elements.blockedCount.textContent = String(development.blockedDivisions);
                elements.expressedCount.textContent =
                    development.expressedGenes + '/' + genome.genes.length;
                elements.fitnessValue.textContent = Morpho.Fitness
                    .evaluateDevelopment(development, genome, points, {
                        blockedDivisionPenalty: parsePenaltyInput()
                    })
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
            playing = true;
            elements.play.textContent = 'Pause';
            playTimer = setInterval(tick, 40);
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
        elements.engineSelect.addEventListener('change', function () {
            var previousMode = engineMode;
            engineMode = elements.engineSelect.value;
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
        });
        viewer.onUserMove = function () {
            render();
        };

        elements.targetShape.addEventListener('change', resetSimulation);
        elements.targetSize.addEventListener('input', resetSimulation);
        elements.targetShow.addEventListener('change', resetSimulation);

        function loadGenomeObject(object) {
            genome = Morpho.Genome.fromJson(object);
            elements.sampleSelect.value = 'custom';
            resetSimulation();
            updateGenomeInfo();
        }

        /*
         * Sample genomes live in ../samples/ (one JSON file per genome,
         * listed in samples/manifest.json). They are fetched live when the
         * viewer is served over HTTP; viewer/js/samples.js is a generated
         * embedded fallback used when fetch() is unavailable (file://).
         */
        function fetchSamples() {
            return fetch('../samples/manifest.json')
                .then(function (response) {
                    if (!response.ok) {
                        throw new Error('manifest HTTP ' + response.status);
                    }
                    return response.json();
                })
                .then(function (manifest) {
                    return Promise.all(manifest.samples.map(function (entry) {
                        return fetch('../samples/' + entry.file)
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

        elements.sampleSelect.addEventListener('change', function () {
            var sample = Morpho.Samples[elements.sampleSelect.value];
            if (sample) {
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
                    loadGenomeObject(JSON.parse(reader.result));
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
        function startRemoteEvolution() {
            stopEvolution();
            stopPlaying();
            var body = {
                target: {
                    shape: elements.targetShape.value,
                    size: parseFloat(elements.targetSize.value),
                    points: 120
                },
                populationSize: parseInt(elements.evolvePopulation.value, 10) || 80,
                generations: parseInt(elements.evolveGenerations.value, 10) || 120,
                genomeLength: parseInt(elements.evolveGenes.value, 10) || 24,
                seed: parseInt(elements.evolveSeed.value, 10) || 1234,
                blockedDivisionPenalty: parsePenaltyInput()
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
            options.populationSize = parseInt(elements.evolvePopulation.value, 10) || 80;
            options.generations = parseInt(elements.evolveGenerations.value, 10) || 120;
            options.genomeLength = parseInt(elements.evolveGenes.value, 10) || 24;
            options.seed = parseInt(elements.evolveSeed.value, 10) || 1234;
            options.blockedDivisionPenalty = parseFloat(elements.evolveBlockedPenalty.value);
            if (!isFinite(options.blockedDivisionPenalty) || options.blockedDivisionPenalty < 0) {
                options.blockedDivisionPenalty = 0.8;
            }
            options.maxCells = 600;
            runner = new Morpho.GaRunner(target, options);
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
                    loadGenomeObject(remote.evolution.best);
                }
                return;
            }
            if (!runner) {
                return;
            }
            loadGenomeObject(JSON.parse(Morpho.Genome.toJson(runner.best().genome)));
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
