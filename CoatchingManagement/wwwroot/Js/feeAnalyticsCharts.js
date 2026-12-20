window.feeAnalyticsCharts = (function () {
    const instances = {};

    function destroyChart(id) {
        if (instances[id]) {
            instances[id].destroy();
            delete instances[id];
        }
    }

    function renderMonthlyChart(canvasId, type, labels, datasets, stacked) {
        const canvas = document.getElementById(canvasId);
        if (!canvas || typeof Chart === 'undefined') return;

        destroyChart(canvasId);

        instances[canvasId] = new Chart(canvas.getContext('2d'), {
            type: type || 'bar',
            data: { labels, datasets },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                interaction: { mode: 'index', intersect: false },
                plugins: {
                    legend: { position: 'top', labels: { boxWidth: 12, font: { size: 11 } } },
                    tooltip: {
                        callbacks: {
                            label: ctx => `${ctx.dataset.label}: PKR ${Number(ctx.raw || 0).toLocaleString()}`
                        }
                    }
                },
                scales: {
                    x: { stacked: !!stacked, grid: { display: false } },
                    y: {
                        stacked: !!stacked,
                        beginAtZero: true,
                        ticks: {
                            callback: val => Number(val).toLocaleString()
                        }
                    }
                }
            }
        });
    }

    function renderDailyChart(canvasId, labels, values, colors, meta) {
        const canvas = document.getElementById(canvasId);
        if (!canvas || typeof Chart === 'undefined') return;

        destroyChart(canvasId);

        instances[canvasId] = new Chart(canvas.getContext('2d'), {
            type: 'bar',
            data: {
                labels,
                datasets: [{
                    label: 'Daily Collection (PKR)',
                    data: values,
                    backgroundColor: colors,
                    borderRadius: 4,
                    maxBarThickness: 18
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        callbacks: {
                            title: items => {
                                const idx = items[0].dataIndex;
                                return meta && meta[idx] ? meta[idx].title : `Day ${items[0].label}`;
                            },
                            label: ctx => {
                                const idx = ctx.dataIndex;
                                const rCount = meta && meta[idx] ? meta[idx].receipts : 0;
                                return `PKR ${Number(ctx.raw || 0).toLocaleString()} (${rCount} receipts)`;
                            }
                        }
                    }
                },
                scales: {
                    x: { grid: { display: false } },
                    y: { beginAtZero: true }
                }
            }
        });
    }

    function renderDonutChart(canvasId, labels, values, colors) {
        const canvas = document.getElementById(canvasId);
        if (!canvas || typeof Chart === 'undefined') return;

        destroyChart(canvasId);

        instances[canvasId] = new Chart(canvas.getContext('2d'), {
            type: 'doughnut',
            data: {
                labels,
                datasets: [{
                    data: values,
                    backgroundColor: colors,
                    borderWidth: 2,
                    borderColor: '#ffffff'
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                cutout: '68%',
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        callbacks: {
                            label: ctx => `${ctx.label}: PKR ${Number(ctx.raw || 0).toLocaleString()}`
                        }
                    }
                }
            }
        });
    }

    function downloadCsv(fileName, content) {
        const blob = new Blob([content], { type: 'text/csv;charset=utf-8;' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    }

    return {
        renderMonthlyChart,
        renderDailyChart,
        renderDonutChart,
        downloadCsv
    };
})();