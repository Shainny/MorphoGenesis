/*
 * Minimal 3D renderer on a 2D canvas: orthographic projection, orbit
 * rotation (drag), zoom (wheel or pinch), depth-sorted disc rendering for
 * cells and translucent dots for the target point cloud.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};

    function clamp(value, min, max) {
        return Math.min(max, Math.max(min, value));
    }

    Morpho.Viewer3D = function (canvas) {
        this.canvas = canvas;
        this.ctx = canvas.getContext('2d');
        this.yaw = 0.6;
        this.pitch = 0.45;
        this.zoom = 1.0;
        this.autoZoom = true;
        this.onUserMove = null;
        this.pointers = new Map();
        this.lastPinchDistance = 0;
        this.attachHandlers();
    };

    Morpho.Viewer3D.prototype.attachHandlers = function () {
        var viewer = this;
        var canvas = this.canvas;

        canvas.addEventListener('pointerdown', function (event) {
            canvas.setPointerCapture(event.pointerId);
            viewer.pointers.set(event.pointerId, { x: event.clientX, y: event.clientY });
        });
        canvas.addEventListener('pointermove', function (event) {
            if (!viewer.pointers.has(event.pointerId)) {
                return;
            }
            var previous = viewer.pointers.get(event.pointerId);
            viewer.pointers.set(event.pointerId, { x: event.clientX, y: event.clientY });
            if (viewer.pointers.size === 2) {
                var points = Array.from(viewer.pointers.values());
                var distance = Math.hypot(points[0].x - points[1].x, points[0].y - points[1].y);
                if (viewer.lastPinchDistance > 0) {
                    viewer.zoom *= distance / viewer.lastPinchDistance;
                    viewer.autoZoom = false;
                }
                viewer.lastPinchDistance = distance;
            } else {
                viewer.yaw += (event.clientX - previous.x) * 0.01;
                viewer.pitch = clamp(viewer.pitch + (event.clientY - previous.y) * 0.01, -1.5, 1.5);
            }
            if (viewer.onUserMove) {
                viewer.onUserMove();
            }
        });
        var release = function (event) {
            viewer.pointers.delete(event.pointerId);
            if (viewer.pointers.size < 2) {
                viewer.lastPinchDistance = 0;
            }
        };
        canvas.addEventListener('pointerup', release);
        canvas.addEventListener('pointercancel', release);
        canvas.addEventListener('wheel', function (event) {
            event.preventDefault();
            viewer.zoom *= event.deltaY < 0 ? 1.1 : 0.9;
            viewer.autoZoom = false;
            if (viewer.onUserMove) {
                viewer.onUserMove();
            }
        }, { passive: false });
    };

    Morpho.Viewer3D.prototype.project = function (position, scale, centerX, centerY) {
        var cosYaw = Math.cos(this.yaw);
        var sinYaw = Math.sin(this.yaw);
        var cosPitch = Math.cos(this.pitch);
        var sinPitch = Math.sin(this.pitch);
        var x1 = position.x * cosYaw - position.z * sinYaw;
        var z1 = position.x * sinYaw + position.z * cosYaw;
        var y2 = position.y * cosPitch - z1 * sinPitch;
        var z2 = position.y * sinPitch + z1 * cosPitch;
        return {
            x: centerX + x1 * scale,
            y: centerY - y2 * scale,
            depth: z2
        };
    };

    Morpho.Viewer3D.prototype.render = function (cells, targetPoints, cellRadius) {
        var canvas = this.canvas;
        var ctx = this.ctx;
        var width = canvas.width;
        var height = canvas.height;
        ctx.fillStyle = '#101319';
        ctx.fillRect(0, 0, width, height);

        var centerX = width / 2;
        var centerY = height / 2;
        var radius = 1;
        var i;
        for (i = 0; i < cells.length; i++) {
            var p = cells[i].position;
            radius = Math.max(radius, Math.abs(p.x), Math.abs(p.y), Math.abs(p.z));
        }
        if (targetPoints) {
            for (i = 0; i < targetPoints.length; i++) {
                var tp = targetPoints[i];
                radius = Math.max(radius, Math.abs(tp.x), Math.abs(tp.y), Math.abs(tp.z));
            }
        }
        if (this.autoZoom) {
            this.zoom = 1.0;
        }
        var scale = Math.min(width, height) * 0.42 / radius * this.zoom;

        if (targetPoints && targetPoints.length > 0) {
            ctx.fillStyle = 'rgba(255, 255, 255, 0.18)';
            for (i = 0; i < targetPoints.length; i++) {
                var projectedTarget = this.project(targetPoints[i], scale, centerX, centerY);
                ctx.beginPath();
                ctx.arc(projectedTarget.x, projectedTarget.y, 1.5, 0, Math.PI * 2);
                ctx.fill();
            }
        }

        var maxBirth = 1;
        for (i = 0; i < cells.length; i++) {
            maxBirth = Math.max(maxBirth, cells[i].birthCycle);
        }
        var drawables = [];
        for (i = 0; i < cells.length; i++) {
            var projected = this.project(cells[i].position, scale, centerX, centerY);
            projected.birthRatio = cells[i].birthCycle / maxBirth;
            drawables.push(projected);
        }
        drawables.sort(function (a, b) {
            return a.depth - b.depth;
        });

        var screenRadius = Math.max(1.5, cellRadius * scale);
        for (i = 0; i < drawables.length; i++) {
            var drawable = drawables[i];
            var depthShade = 0.6 + 0.4 * clamp((drawable.depth / (radius + 1) + 1) / 2, 0, 1);
            var hue = 205 - drawable.birthRatio * 130;
            var light = 30 + depthShade * 35;
            ctx.fillStyle = 'hsl(' + hue.toFixed(0) + ', 70%, ' + light.toFixed(0) + '%)';
            ctx.beginPath();
            ctx.arc(drawable.x, drawable.y, screenRadius, 0, Math.PI * 2);
            ctx.fill();
        }
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
