import { Component, input, effect } from '@angular/core';
import { CommonModule } from '@angular/common';
import { BaseChartDirective } from 'ng2-charts';
import {
  Chart,
  ChartConfiguration,
  ChartData,
  LineController,
  LineElement,
  PointElement,
  LinearScale,
  TimeScale,
  Title,
  Tooltip,
  Legend,
  Filler,
} from 'chart.js';
import 'chartjs-adapter-date-fns';
import { DataPoint } from '../../models/datapoint.model';

Chart.register(
  LineController,
  LineElement,
  PointElement,
  LinearScale,
  TimeScale,
  Title,
  Tooltip,
  Legend,
  Filler
);

const SERIES_COLORS = [
  '#42a5f5', '#ef5350', '#66bb6a', '#ffa726', '#ab47bc',
  '#26c6da', '#ec407a', '#8d6e63', '#78909c', '#d4e157',
  '#5c6bc0', '#29b6f6', '#ff7043', '#9ccc65', '#ffca28',
  '#7e57c2', '#26a69a', '#f06292', '#bdbdbd', '#aed581',
];

@Component({
  selector: 'app-time-chart',
  standalone: true,
  imports: [CommonModule, BaseChartDirective],
  templateUrl: './time-chart.component.html',
  styleUrl: './time-chart.component.scss',
})
export class TimeChartComponent {
  readonly dataPoints = input<DataPoint[]>([]);

  chartData: ChartData<'line'> = { datasets: [] };
  chartOptions: ChartConfiguration<'line'>['options'] = {
    responsive: true,
    maintainAspectRatio: false,
    animation: { duration: 300 },
    plugins: {
      legend: {
        display: true,
        position: 'top',
        labels: {
          color: '#e0e0e0',
          font: { size: 11 },
          boxWidth: 14,
          padding: 12,
        },
      },
      tooltip: {
        mode: 'index',
        intersect: false,
        callbacks: {
          title: (items) => {
            if (items.length > 0) {
              const raw = items[0].raw as { x: number; y: number };
              return new Date(raw.x).toISOString();
            }
            return '';
          },
        },
      },
    },
    scales: {
      x: {
        type: 'time',
        time: {
          displayFormats: {
            millisecond: 'HH:mm:ss.SSS',
            second: 'HH:mm:ss',
            minute: 'HH:mm',
          },
          tooltipFormat: 'yyyy-MM-dd HH:mm:ss.SSS',
        },
        title: {
          display: true,
          text: 'UST (UTC)',
          color: '#aaaaaa',
        },
        ticks: { color: '#aaaaaa', maxRotation: 45 },
        grid: { color: 'rgba(255,255,255,0.08)' },
      },
      y: {
        title: {
          display: true,
          text: 'Value',
          color: '#aaaaaa',
        },
        ticks: { color: '#aaaaaa' },
        grid: { color: 'rgba(255,255,255,0.08)' },
      },
    },
    interaction: {
      mode: 'nearest',
      axis: 'x',
      intersect: false,
    },
  };

  constructor() {
    effect(() => {
      const points = this.dataPoints();
      this.updateChart(points);
    });
  }

  private updateChart(points: DataPoint[]): void {
    const grouped = new Map<string, { x: number; y: number }[]>();

    for (const p of points) {
      if (!grouped.has(p.uniqueIdentifier)) {
        grouped.set(p.uniqueIdentifier, []);
      }
      grouped.get(p.uniqueIdentifier)!.push({
        x: new Date(p.ust).getTime(),
        y: p.value,
      });
    }

    // Sort each series by time
    for (const series of grouped.values()) {
      series.sort((a, b) => a.x - b.x);
    }

    const identifiers = Array.from(grouped.keys()).sort();

    this.chartData = {
      datasets: identifiers.map((id, i) => ({
        label: id,
        data: grouped.get(id)!,
        borderColor: SERIES_COLORS[i % SERIES_COLORS.length],
        backgroundColor: SERIES_COLORS[i % SERIES_COLORS.length] + '33',
        borderWidth: 1.5,
        pointRadius: points.length > 500 ? 0 : 2,
        pointHoverRadius: 4,
        tension: 0,
        fill: false,
      })),
    };
  }
}
