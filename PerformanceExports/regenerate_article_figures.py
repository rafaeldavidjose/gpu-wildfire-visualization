"""
Regenerate the two-panel article figures (Fig. 9 desktop, Fig. 10 laptop)
from the exported Unity performance CSVs.

GPU frame-time samples where the profiler recorder returned no valid value
(legacy CSVs: rows where GPU == 0.8 * CPU exactly, the old logger fallback;
new CSVs: rows where GPU == 0) are excluded from the GPU series and from all
GPU statistics. CPU and FPS series are unaffected.

Outputs:
  performance_metrics.(png|pdf)  - desktop: active objects + CPU/GPU frame times
  metrics_laptop.(png|pdf)       - laptop: FPS + CPU/GPU frame times
"""

import numpy as np
import pandas as pd
import matplotlib.pyplot as plt

DESKTOP_CSV = "performance_2025-09-14_16-55-51.csv"
LAPTOP_CSV = "performance_2025-09-14_16-10-54.csv"

COLORS = {
    'fps': '#2E8B57',
    'target': '#DC143C',
    'fire_objects': '#FF6347',
    'cpu': '#FF8C00',
    'gpu': '#9370DB',
}

plt.rcParams['font.family'] = 'Times New Roman'
plt.rcParams['font.size'] = 15


def load(csv_file):
    df = pd.read_csv(csv_file)
    df = df.dropna()
    df = df[(df['FrameRate(FPS)'] > 1) & (df['FrameRate(FPS)'] < 500)]
    df['Time_display'] = df['Time(s)'] / 60
    # Mask GPU samples with no valid recorder value:
    # legacy fallback rows (gpu == 0.8 * cpu exactly) and empty samples (gpu <= 0)
    synthetic = (df['GPUFrameTime(ms)'] - 0.8 * df['CPUFrameTime(ms)']).abs() < 1e-3
    invalid = synthetic | (df['GPUFrameTime(ms)'] <= 0)
    df['GPU_valid'] = df['GPUFrameTime(ms)'].where(~invalid, np.nan)
    n_excl = int(invalid.sum())
    print(f"{csv_file}: {len(df)} rows, {n_excl} GPU samples excluded "
          f"({100.0 * n_excl / len(df):.1f}%)")
    return df


def stat_box(ax, text):
    ax.text(0.02, 0.98, text, transform=ax.transAxes, fontsize=13, va='top',
            bbox=dict(boxstyle='round,pad=0.3', facecolor='white', alpha=0.8),
            zorder=100)


def frame_time_panel(ax, df):
    ax.plot(df['Time_display'], df['CPUFrameTime(ms)'], color=COLORS['cpu'],
            linewidth=1.5, label='CPU Frame Time')
    ax.plot(df['Time_display'], df['GPU_valid'], color=COLORS['gpu'],
            linewidth=1.5, label='GPU Frame Time')
    ax.set_xlabel('Time (minutes)', fontsize=15)
    ax.set_ylabel('Processing Time (ms)', fontsize=15)
    ax.grid(True, alpha=0.3)
    ax.legend(fontsize=13, loc='upper right')

    cpu_mean = df['CPUFrameTime(ms)'].mean()
    cpu_peak = df['CPUFrameTime(ms)'].max()
    gpu_mean = df['GPU_valid'].mean()
    gpu_peak = df['GPU_valid'].max()
    stat_box(ax, f'CPU Peak: {cpu_peak:.1f}ms\nCPU Mean: {cpu_mean:.1f}ms\n'
                 f'GPU Peak: {gpu_peak:.1f}ms\nGPU Mean: {gpu_mean:.1f}ms')
    return cpu_mean, cpu_peak, gpu_mean, gpu_peak


def panel_labels(fig, axes):
    for ax, label in zip(axes, ['(a)', '(b)']):
        pos = ax.get_position()
        fig.text((pos.x0 + pos.x1) / 2, 0.01, label, ha='center', va='bottom',
                 fontsize=26)


def make_desktop():
    df = load(DESKTOP_CSV)
    fig, axes = plt.subplots(1, 2, figsize=(15, 6.8))

    ax1 = axes[0]
    ax1.plot(df['Time_display'], df['ActiveFireObjects'],
             color=COLORS['fire_objects'], linewidth=2.0,
             label='Active Fire Objects')
    ax1.set_xlabel('Time (minutes)', fontsize=15)
    ax1.set_ylabel('Active Fire Objects', fontsize=15)
    ax1.grid(True, alpha=0.3)
    ax1.legend(fontsize=13, loc='upper right')
    stat_box(ax1, f"Max: {df['ActiveFireObjects'].max()}\n"
                  f"Mean: {df['ActiveFireObjects'].mean():.1f}")

    stats = frame_time_panel(axes[1], df)

    fig.tight_layout(rect=(0, 0.06, 1, 1))
    panel_labels(fig, axes)
    fig.savefig('performance_metrics.png', dpi=200, facecolor='white')
    fig.savefig('performance_metrics.pdf', facecolor='white')
    plt.close(fig)
    print('  desktop CPU mean %.2f peak %.2f | GPU mean %.2f peak %.2f' % stats)


def make_laptop():
    df = load(LAPTOP_CSV)
    fig, axes = plt.subplots(1, 2, figsize=(15, 6.8))

    ax1 = axes[0]
    fps = df['FrameRate(FPS)']
    ax1.plot(df['Time_display'], fps, color=COLORS['fps'], linewidth=1.5,
             label='FPS')
    ax1.axhline(y=60, color=COLORS['target'], linestyle='--', alpha=0.7,
                linewidth=2, label='60 FPS target')
    ax1.set_xlabel('Time (minutes)', fontsize=15)
    ax1.set_ylabel('Frame Rate (FPS)', fontsize=15)
    ax1.grid(True, alpha=0.3)
    ax1.legend(fontsize=13, loc='upper right')
    stat_box(ax1, f'Mean: {fps.mean():.1f}\nStd: ±{fps.std():.1f}')

    stats = frame_time_panel(axes[1], df)

    fig.tight_layout(rect=(0, 0.06, 1, 1))
    panel_labels(fig, axes)
    fig.savefig('metrics_laptop.png', dpi=200, facecolor='white')
    fig.savefig('metrics_laptop.pdf', facecolor='white')
    plt.close(fig)
    print('  laptop FPS mean %.1f std %.1f' % (fps.mean(), fps.std()))
    print('  laptop CPU mean %.2f peak %.2f | GPU mean %.2f peak %.2f' % stats)


if __name__ == '__main__':
    make_desktop()
    make_laptop()
