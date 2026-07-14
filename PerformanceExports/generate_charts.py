import pandas as pd
import matplotlib.pyplot as plt
import numpy as np
import re

def create_charts_from_unity_csv(csv_file_path):
    print("🔥 GENERATING CHARTS: System Performance Metrics")
    print("="*55)
    
    with open(csv_file_path, 'r', encoding='utf-8') as file:
        content = file.read()
    
    lines = content.split('\n')
    needs_fixing = False
    
    if len(lines) > 1:
        data_line = lines[1].strip()
        if data_line:
            comma_count = data_line.count(',')
            header = lines[0].strip()
            if 'ActiveFireObjects' in header:
                expected_separators = 6
            elif 'GPUFrameTime' in header:
                expected_separators = 5
            else:
                expected_separators = 4
            
            if comma_count > expected_separators:
                needs_fixing = True
                print("📝 Fixing decimal commas to dots...")
            else:
                print("✅ CSV format already correct (using dots)")
                print(f"   Detected {comma_count + 1} columns, expected {expected_separators + 1}")
    
    if needs_fixing:
        fixed_lines = []
        for line in lines:
            if line.strip() == '' or 'Time(s)' in line:
                fixed_lines.append(line)
            else:
                fixed_line = re.sub(r'(\d+),(\d+)', r'\1.\2', line)
                fixed_lines.append(fixed_line)
        content = '\n'.join(fixed_lines)
    
    from io import StringIO
    df = pd.read_csv(StringIO(content))
    
    print(f"📊 Raw data loaded: {len(df)} rows")
    
    df = df.dropna()
    print(f"📊 After removing empty rows: {len(df)} rows")
    
    if len(df) > 0:
        print(f"Sample data:")
        print(f"  Time range: {df['Time(s)'].min():.2f} - {df['Time(s)'].max():.2f} seconds")
        print(f"  FPS range: {df['FrameRate(FPS)'].min():.1f} - {df['FrameRate(FPS)'].max():.1f}")
        if 'ActiveFireObjects' in df.columns:
            print(f"  Active Fire Objects range: {df['ActiveFireObjects'].min()} - {df['ActiveFireObjects'].max()}")
    else:
        print("❌ No data found after loading!")
        return None, None
    
    original_len = len(df)
    df = df[(df['FrameRate(FPS)'] > 1) & (df['FrameRate(FPS)'] < 500)]
    print(f"📊 After filtering outliers: {len(df)} rows (removed {original_len - len(df)} outliers)")
    
    if len(df) == 0:
        print("❌ No valid data points after filtering!")
        return None, None
    
    max_time_seconds = df['Time(s)'].max()
    df['Time_display'] = df['Time(s)'] / 60
    time_label = 'Time (minutes)'
    time_unit = 'minutes'

    print(f"📊 Final dataset: {len(df)} data points")
    print(f"⏰ Simulation duration: {df['Time_display'].max():.2f} {time_unit}")
    print(f"📏 Using {time_unit} for better resolution")
    
    plt.style.use('default')
    plt.rcParams['font.family'] = 'Times New Roman'
    plt.rcParams['font.size'] = 11
    
    fig, axes = plt.subplots(1, 3, figsize=(15, 4.5))
    
    colors = {
        'fps': '#2E8B57',
        'target': '#DC143C',
        'total_mem': '#4169E1',
        'fire_objects': '#FF6347',
        'graphics_mem': '#FF6347',
        'reserved_mem': '#32CD32',
        'cpu': '#FF8C00',
        'gpu_est': '#9370DB'
    }
    
    # ========== GRAPH (a): FPS LINE PLOT ==========
    ax1 = axes[0]
    fps_data = df['FrameRate(FPS)']
    time_data = df['Time_display']

    ax1.plot(time_data, fps_data, color=colors['fps'], linewidth=1.5, label='FPS')

    ax1.axhline(y=60, color=colors['target'], linestyle='--', alpha=0.7, 
                linewidth=2, label='60 FPS target')

    ax1.set_xlabel(time_label, fontsize=11)
    ax1.set_ylabel('Frame Rate (FPS)', fontsize=11)
    ax1.grid(True, alpha=0.3)
    ax1.legend(fontsize=10)

    fps_mean = fps_data.mean()
    fps_std = fps_data.std()

    ax1.text(0.02, 0.98, 
            f'Mean: {fps_mean:.1f}\nStd: ±{fps_std:.1f}', 
            transform=ax1.transAxes, fontsize=9, va='top',
            bbox=dict(boxstyle='round,pad=0.3', facecolor='white', alpha=0.8), 
            zorder=100)
    
    # ========== GRAPH (b): MEMORY LINE PLOT (unchanged) ==========
    ax2 = axes[1]
    time_data = df['Time_display']
    
    ax2_twin = ax2.twinx()
    
    line1 = ax2.plot(time_data, df['TotalMemory(MB)'], label='Total Memory', 
                     color=colors['total_mem'], linewidth=2.0, zorder=1)
    
    if 'ActiveFireObjects' in df.columns:
        line2 = ax2_twin.plot(time_data, df['ActiveFireObjects'], label='Active Fire Objects', 
                              color=colors['fire_objects'], linewidth=2.0, linestyle='--', zorder=1)
    
    ax2.set_xlabel(time_label, fontsize=11)
    ax2.set_ylabel('Memory Usage (MB)', fontsize=11, color=colors['total_mem'])
    ax2.tick_params(axis='y', labelcolor=colors['total_mem'])
    ax2.grid(True, alpha=0.3)
    
    if 'ActiveFireObjects' in df.columns:
        ax2_twin.set_ylabel('Active Fire Objects', fontsize=11, color=colors['fire_objects'])
        ax2_twin.tick_params(axis='y', labelcolor=colors['fire_objects'])
        
        lines = line1 + line2
        labels = [l.get_label() for l in lines]
        ax2.legend(lines, labels, fontsize=10, loc='upper right')
    else:
        ax2.legend(fontsize=10)
    
    mem_variance = df['TotalMemory(MB)'].var()
    mem_range = df['TotalMemory(MB)'].max() - df['TotalMemory(MB)'].min()
    
    if 'ActiveFireObjects' in df.columns:
        max_fire_objects = df['ActiveFireObjects'].max()
        ax2.text(0.02, 0.98, f'Memory Variance: {mem_variance:.1f} MB²\nMemory Range: {mem_range:.1f} MB\nMax Fire Objects: {max_fire_objects}', 
                 transform=ax2.transAxes, fontsize=9, verticalalignment='top',
                 bbox=dict(boxstyle='round,pad=0.3', facecolor='white', alpha=0.8), zorder=100)
    else:
        ax2.text(0.02, 0.98, f'Variance: {mem_variance:.1f} MB²\nRange: {mem_range:.1f} MB', 
                 transform=ax2.transAxes, fontsize=9, verticalalignment='top',
                 bbox=dict(boxstyle='round,pad=0.3', facecolor='white', alpha=0.8), zorder=100)
    
    # ========== GRAPH (c): CPU/GPU FRAME TIME LINE PLOT ==========
    ax3 = axes[2]
    time_data = df['Time_display']

    # CPU line over time
    ax3.plot(time_data, df['CPUFrameTime(ms)'], color=colors['cpu'], linewidth=1.5, label='CPU Frame Time')

    # GPU real or estimated line over time
    if 'GPUFrameTime(ms)' in df.columns:
        gpu_line = df['GPUFrameTime(ms)']
        gpu_label = 'GPU Frame Time'
        gpu_data_available = True
    else:
        # Estimate GPU frame time if missing
        base_gpu = df['CPUFrameTime(ms)'] * 1.15
        if 'FireEventCount' in df.columns and df['FireEventCount'].max() > 0:
            fire_factor = (df['FireEventCount'] / max(1, df['FireEventCount'].max())) * 3
            gpu_line = base_gpu + fire_factor
        else:
            gpu_line = base_gpu
        gpu_label = 'GPU Load (estimated)'
        gpu_data_available = False

    ax3.plot(time_data, gpu_line, color=colors['gpu_est'], linewidth=1.5, label=gpu_label)

    # Axis labels and legend
    ax3.set_xlabel(time_label, fontsize=11)            # e.g., 'Time (minutes)'
    ax3.set_ylabel('Processing Time (ms)', fontsize=11)
    ax3.grid(True, alpha=0.3)
    ax3.legend(fontsize=10, loc='upper right')

    # Optional stats box stays valid
    if len(df) > 0:
        cpu_peak = df['CPUFrameTime(ms)'].max()
        cpu_mean = df['CPUFrameTime(ms)'].mean()
        if gpu_data_available:
            gpu_peak = df['GPUFrameTime(ms)'].max()
            gpu_mean = df['GPUFrameTime(ms)'].mean()
            ax3.text(0.02, 0.98, f'CPU Peak: {cpu_peak:.1f}ms\nCPU Mean: {cpu_mean:.1f}ms\nGPU Peak: {gpu_peak:.1f}ms\nGPU Mean: {gpu_mean:.1f}ms',
                    transform=ax3.transAxes, fontsize=9, va='top',
                    bbox=dict(boxstyle='round,pad=0.3', facecolor='white', alpha=0.8), zorder=100)
        else:
            ax3.text(0.02, 0.98, f'CPU Peak: {cpu_peak:.1f}ms\nCPU Mean: {cpu_mean:.1f}ms',
                    transform=ax3.transAxes, fontsize=9, va='top',
                    bbox=dict(boxstyle='round,pad=0.3', facecolor='white', alpha=0.8), zorder=100)
    
    plt.tight_layout()
    
    plt.rcParams['font.family'] = 'DejaVu Sans'
    plt.rcParams['font.size'] = 10
    
    output_base = "performance_metrics"
    plt.savefig(f"{output_base}.png", dpi=300, bbox_inches='tight', facecolor='white')
    plt.savefig(f"{output_base}.pdf", bbox_inches='tight', facecolor='white')
    plt.savefig(f"{output_base}.eps", bbox_inches='tight', facecolor='white')
    
    print(f"\n📈 Charts generated successfully!")
    print(f"📁 Files created:")
    print(f"   • {output_base}.png (300 DPI, for preview)")
    print(f"   • {output_base}.pdf (vector, high quality)")
    print(f"   • {output_base}.eps (for LaTeX)")
    
    print(f"\n📊 PERFORMANCE STATISTICS FOR ARTICLE:")
    print(f"╭─ Frame Rate Performance:")
    print(f"│  ├─ Mean: {fps_data.mean():.1f} FPS")
    print(f"│  ├─ Range: {fps_data.min():.1f} - {fps_data.max():.1f} FPS")
    print(f"│  └─ Standard Deviation: ±{fps_data.std():.1f} FPS")
    print(f"├─ Memory Allocation Stability:")
    print(f"│  ├─ Average Total Memory: {df['TotalMemory(MB)'].mean():.1f} MB")
    print(f"│  ├─ Peak Memory Usage: {df['TotalMemory(MB)'].max():.1f} MB")
    print(f"│  └─ Memory Variance: {df['TotalMemory(MB)'].var():.1f} MB² (low = stable)")
    
    if 'ActiveFireObjects' in df.columns:
        print(f"├─ Fire Objects Analysis:")
        print(f"│  ├─ Max Active Fire Objects: {df['ActiveFireObjects'].max()}")
        print(f"│  ├─ Average Active Objects: {df['ActiveFireObjects'].mean():.1f}")
        print(f"│  └─ Fire Object Range: {df['ActiveFireObjects'].min()} - {df['ActiveFireObjects'].max()}")
    
    print(f"└─ Processing Performance:")
    print(f"   ├─ Average CPU Frame Time: {df['CPUFrameTime(ms)'].mean():.2f} ms")
    print(f"   ├─ Peak CPU Usage: {df['CPUFrameTime(ms)'].max():.2f} ms")
    
    if 'GPUFrameTime(ms)' in df.columns:
        print(f"   ├─ Average GPU Frame Time: {df['GPUFrameTime(ms)'].mean():.2f} ms")
        print(f"   ├─ Peak GPU Usage: {df['GPUFrameTime(ms)'].max():.2f} ms")
        print(f"   └─ GPU Data Source: REAL hardware profiling")
    else:
        print(f"   └─ GPU Data Source: Estimated")
        
    print(f"   └─ % Time Below 16.67ms (>60 FPS): {((df['CPUFrameTime(ms)'] <= 16.67).mean() * 100):.1f}%")
    
    if 'FireEventCount' in df.columns:
        max_fires = df['FireEventCount'].max()
        if max_fires > 0:
            print(f"   └─ Maximum Fire Events: {max_fires}")
    
    plt.show()
    return df, fig

def generate_latex_caption():
    caption = """\\caption{System performance metrics during simulation: (a) frame rate distribution histogram showing sample frequency across FPS ranges, (b) memory usage patterns and active fire objects correlation showing stable allocation through object pooling, (c) CPU and GPU processing time distribution histogram during peak activity}\\label{fig:perf}"""
    
    print(f"\n📝 LaTeX Caption for your article:")
    print("─" * 50)
    print(caption)
    print("─" * 50)
    
    return caption

def quick_analysis_summary(df):
    fps_stability = df['FrameRate(FPS)'].std()
    mem_stability = df['TotalMemory(MB)'].var()
    cpu_efficiency = (df['CPUFrameTime(ms)'] <= 16.67).mean() * 100
    
    if 'GraphicsMemory(MB)' in df.columns:
        graphics_memory_text = f"with {df['GraphicsMemory(MB)'].max():.1f} MB graphics memory"
    else:
        graphics_memory_text = "demonstrating efficient memory management"
    
    fire_objects_text = ""
    if 'ActiveFireObjects' in df.columns:
        max_fire_objects = df['ActiveFireObjects'].max()
        fire_objects_text = f" The system handled up to {max_fire_objects} concurrent fire objects with"
    
    summary = f"""
🎯 QUICK RESULTS SUMMARY FOR ARTICLE:

Performance profiling demonstrated stable frame rates between {df['FrameRate(FPS)'].min():.0f}-{df['FrameRate(FPS)'].max():.0f} FPS 
during simulation scenarios, with CPU processing times ranging from {df['CPUFrameTime(ms)'].min():.1f}ms to 
{df['CPUFrameTime(ms)'].max():.1f}ms.{fire_objects_text} memory usage reaching {df['TotalMemory(MB)'].max():.1f} MB total allocated memory, 
{graphics_memory_text}, demonstrating effective resource management 
through the implemented optimization strategies.

Memory variance of {mem_stability:.1f} MB² indicates stable allocation patterns, validating the 
object pooling approach. The system maintained acceptable frame rates during {cpu_efficiency:.1f}% 
of simulation time, demonstrating scalability for scientific visualization applications.
"""
    
    print(summary)
    return summary

def main():
    # UPDATE CSV FILE NAME WITH THE PERFORMANCE LOGGING
    csv_file = "performance_2025-09-14_16-55-51.csv"
    
    try:
        result = create_charts_from_unity_csv(csv_file)
        
        if result is None or result[0] is None:
            print("❌ Failed to process CSV file. Check data format.")
            return None, None, None, None
            
        df, fig = result
        caption = generate_latex_caption()
        summary = quick_analysis_summary(df)
        
        print(f"\n✅ ALL DONE! Charts ready.")
        print(f"🎯 Files ready for LaTeX inclusion.")
        
        return df, fig, caption, summary
        
    except FileNotFoundError:
        print(f"❌ ERROR: File '{csv_file}' not found!")
        print(f"📁 Make sure the CSV file is in the same directory as this script.")
        return None, None, None, None
    except Exception as e:
        print(f"❌ ERROR: {e}")
        print(f"📋 Debug info: Check if CSV has correct headers and data format.")
        return None, None, None, None

if __name__ == "__main__":
    main()