Feature: Monitoring

  Rule: Monitoring.NvidiaSmi
    GPU memory and utilization are read from nvidia-smi; a value it cannot report is shown as unknown, and no output means no GPU.

    Scenario: All values are reported
      When the nvidia-smi output "3120, 8188, 97" is parsed
      Then the GPU has used 3120, total 8188 and utilization 97

    Scenario: Values that are not available
      When the nvidia-smi output "[N/A], 8188, [N/A]" is parsed
      Then the GPU has used unknown, total 8188 and utilization unknown

    Scenario: No output
      When the nvidia-smi output "" is parsed
      Then there is no GPU
