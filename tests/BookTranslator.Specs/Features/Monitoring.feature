Feature: Monitoring

  Rule: Monitoring.NvidiaSmi
    GPU memory and utilization are read from nvidia-smi; a value it cannot report is shown as unknown, and no output means no GPU.

    Scenario Outline: The output becomes a reading
      When the nvidia-smi output <output> is parsed
      Then the GPU reading is <reading>

      Examples:
        | output               | reading                                           |
        | "3120, 8188, 97"     | "used 3120, total 8188, utilization 97"           |
        | "[N/A], 8188, [N/A]" | "used unknown, total 8188, utilization unknown"   |
        | ""                   | (null)                                            |

    Scenario: The system's number format does not matter
      Given the system culture is "hu-HU"
      When the nvidia-smi output "3120, 8188, 97" is parsed
      Then the GPU reading is "used 3120, total 8188, utilization 97"
