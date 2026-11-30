window.biomechanicsCharts = {
    instances: {},

    getOrCreateChart: function (elementId) {
        const el = document.getElementById(elementId);
        if (!el || typeof echarts === 'undefined') {
            return null;
        }

        const existing = this.instances[elementId];
        if (existing && existing.el === el && !existing.chart.isDisposed()) {
            return existing.chart;
        }

        this.disposeChart(elementId);
        const chart = echarts.init(el, null, { renderer: 'canvas' });
        const resizeHandler = () => {
            if (!chart.isDisposed()) chart.resize();
        };
        window.addEventListener('resize', resizeHandler);
        let resizeObserver = null;
        if (typeof ResizeObserver !== 'undefined') {
            resizeObserver = new ResizeObserver(resizeHandler);
            resizeObserver.observe(el);
        }
        this.instances[elementId] = { el, chart, resizeHandler, resizeObserver };
        return chart;
    },

    renderExperimentalAndSimulationChart: function (elementId, title, expPoints, simPoints) {
        const chart = this.getOrCreateChart(elementId);
        if (!chart) return false;

        const segmentNames = {
            '0': 'Unknown',
            '1': 'Ramp',
            '2': 'Relaxation',
            '3': 'Descent',
            '4': 'Recovery'
        };

        const segmentColors = {
            'Unknown': '#94a3b8',
            'Ramp': '#38bdf8',
            'Relaxation': '#22c55e',
            'Descent': '#f59e0b',
            'Recovery': '#a855f7'
        };

        const grouped = {};
        if (Array.isArray(expPoints)) {
            for (const pt of expPoints) {
                const rawVal = pt.segmentType ?? 'Experimental';
                const rawSeg = String(rawVal).trim() || 'Experimental';
                const seg = segmentNames[rawSeg] || rawSeg;
                if (!grouped[seg]) grouped[seg] = [];
                grouped[seg].push([pt.time, pt.stress]);
            }
        }

        const series = Object.keys(grouped).map(seg => ({
            name: `Experimental (${seg})`,
            type: 'scatter',
            symbolSize: 4,
            large: true,
            itemStyle: { color: segmentColors[seg] || '#94a3b8' },
            data: grouped[seg]
        }));

        if (Array.isArray(simPoints) && simPoints.length > 0) {
            series.push({
                name: 'Model Fit Simulation',
                type: 'line',
                showSymbol: false,
                lineStyle: { width: 2.5, color: '#ef4444' },
                data: simPoints.map(pt => [pt.time, pt.stress])
            });
        }

        chart.setOption({
            backgroundColor: 'transparent',
            title: { text: title || '', textStyle: { color: '#f1f5f9', fontSize: 14 } },
            tooltip: { trigger: 'axis' },
            legend: { top: 28, textStyle: { color: '#cbd5e1' } },
            grid: { left: 60, right: 25, top: 75, bottom: 65 },
            xAxis: {
                type: 'value',
                name: 'Time (s)',
                nameTextStyle: { color: '#94a3b8' },
                axisLabel: { color: '#94a3b8' },
                splitLine: { lineStyle: { color: '#334155' } }
            },
            yAxis: {
                type: 'value',
                name: 'Stress (MPa)',
                nameTextStyle: { color: '#94a3b8' },
                axisLabel: { color: '#94a3b8' },
                splitLine: { lineStyle: { color: '#334155' } }
            },
            dataZoom: [
                { type: 'inside', xAxisIndex: 0 },
                { type: 'slider', xAxisIndex: 0, bottom: 10 }
            ],
            series: series
        }, { notMerge: true });
        return true;
    },

    renderSensitivityChart: function (elementId, title, points) {
        const chart = this.getOrCreateChart(elementId);
        if (!chart) return false;

        const safePoints = Array.isArray(points) ? points : [];
        chart.setOption({
            backgroundColor: 'transparent',
            title: { text: title || '', textStyle: { color: '#f1f5f9', fontSize: 14 } },
            tooltip: { trigger: 'axis' },
            legend: { top: 28, textStyle: { color: '#cbd5e1' } },
            grid: { left: 65, right: 75, top: 80, bottom: 70 },
            xAxis: {
                type: 'value',
                name: 'Variable Value',
                nameLocation: 'middle',
                nameGap: 32,
                nameTextStyle: { color: '#94a3b8' },
                axisLabel: { color: '#94a3b8' },
                splitLine: { lineStyle: { color: '#334155' } }
            },
            yAxis: [
                {
                    type: 'value',
                    name: 'Stress (MPa)',
                    nameTextStyle: { color: '#94a3b8' },
                    axisLabel: { color: '#94a3b8' },
                    splitLine: { lineStyle: { color: '#334155' } }
                },
                {
                    type: 'value',
                    name: 'Delta (%)',
                    nameTextStyle: { color: '#94a3b8' },
                    axisLabel: { color: '#94a3b8' },
                    splitLine: { show: false }
                }
            ],
            dataZoom: [
                { type: 'inside', xAxisIndex: 0 },
                { type: 'slider', xAxisIndex: 0, bottom: 10 }
            ],
            series: [
                {
                    name: 'Initial Stress',
                    type: 'line',
                    yAxisIndex: 0,
                    itemStyle: { color: '#38bdf8' },
                    data: safePoints.map(p => [p.variableValue, p.initialStress])
                },
                {
                    name: 'Final Stress',
                    type: 'line',
                    yAxisIndex: 0,
                    itemStyle: { color: '#22c55e' },
                    data: safePoints.map(p => [p.variableValue, p.finalStress])
                },
                {
                    name: '% Delta Stress',
                    type: 'line',
                    yAxisIndex: 1,
                    itemStyle: { color: '#f59e0b' },
                    data: safePoints.map(p => [p.variableValue, p.percentageDeltaStress])
                }
            ]
        }, { notMerge: true });
        return true;
    },

    clearChart: function (elementId) {
        const entry = this.instances[elementId];
        if (entry && !entry.chart.isDisposed()) {
            entry.chart.clear();
        }
    },

    disposeChart: function (elementId) {
        const entry = this.instances[elementId];
        if (entry) {
            window.removeEventListener('resize', entry.resizeHandler);
            if (entry.resizeObserver) {
                entry.resizeObserver.disconnect();
            }
            if (!entry.chart.isDisposed()) {
                entry.chart.dispose();
            }
            delete this.instances[elementId];
        }
    }
};
