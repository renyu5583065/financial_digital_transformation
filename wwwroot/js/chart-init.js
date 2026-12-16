(function () {
    var hf = document.getElementById('chartData');
    if (!hf || !hf.textContent.trim()) return;
    var payload = JSON.parse(hf.textContent);
    var ctx = document.getElementById('stockRiskChart');
    if (!ctx) return;

    var riskBgPlugin = {
        id: 'riskBgPlugin',
        beforeDraw: function (chart) {
            var c = chart.ctx;
            var xAxis = chart.scales.x;
            var yAxis = chart.scales.y;
            if (!xAxis || !yAxis || !payload.risks) return;

            c.save();
            for (var i = 0; i < payload.risks.length; i++) {
                var xCenter = xAxis.getPixelForValue(i);
                var prevX = i > 0 ? xAxis.getPixelForValue(i - 1) : xCenter;
                var nextX = i < payload.risks.length - 1 ? xAxis.getPixelForValue(i + 1) : xCenter;
                var left = i === 0 ? xAxis.left : (prevX + xCenter) / 2;
                var right = i === payload.risks.length - 1 ? xAxis.right : (xCenter + nextX) / 2;

                var r = payload.risks[i];
                if (r === 'High') {
                    c.fillStyle = 'rgba(184, 59, 43, 0.16)';
                } else if (r === 'Medium') {
                    c.fillStyle = 'rgba(20, 23, 26, 0.08)';
                } else {
                    c.fillStyle = 'rgba(247, 246, 242, 0.4)';
                }
                c.fillRect(left, yAxis.top, right - left, yAxis.bottom - yAxis.top);
            }
            c.restore();
        }
    };

    var pointRadii = [];
    var pointColors = [];
    for (var i = 0; i < payload.labels.length; i++) {
        if (i === payload.selectedIndex) {
            pointRadii.push(5.5);
            pointColors.push('#B83B2B');
        } else {
            pointRadii.push(0);
            pointColors.push('#14171A');
        }
    }

    new Chart(ctx, {
        type: 'line',
        data: {
            labels: payload.labels,
            datasets: [{
                label: '收盤價',
                data: payload.closes,
                borderColor: '#14171A',
                borderWidth: 1.8,
                tension: 0.1,
                pointRadius: pointRadii,
                pointBackgroundColor: pointColors,
                pointHoverRadius: 4.5
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: { display: false },
                tooltip: {
                    backgroundColor: '#14171A',
                    titleColor: '#F7F6F2',
                    bodyColor: '#F7F6F2',
                    cornerRadius: 0,
                    callbacks: {
                        afterLabel: function (context) {
                            var idx = context.dataIndex;
                            var r = payload.risks[idx];
                            var rText = r === 'High' ? '高風險' : (r === 'Medium' ? '中風險' : '低風險');
                            return '風險等級：' + rText;
                        }
                    }
                }
            },
            scales: {
                x: {
                    grid: { display: false },
                    border: { color: '#14171A', width: 0.75 },
                    ticks: { maxTicksLimit: 8, color: '#687078', font: { size: 13, family: 'Noto Sans TC' } }
                },
                y: {
                    grid: { color: '#DEDCD4', lineWidth: 0.6 },
                    border: { display: false },
                    ticks: { color: '#687078', font: { size: 13, family: 'Noto Sans TC' } }
                }
            }
        },
        plugins: [riskBgPlugin]
    });
})();
