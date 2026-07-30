import sys

with open(r'C:\Unity\Block\Assets\Scripts\Simulation\SimulationRunner.cs', 'r', encoding='mbcs', errors='ignore') as f:
    lines = f.readlines()

lines[55] = '        [Header("Settings")]\n'
lines[56] = '        [Tooltip("Prefab: Assets/Prefabs/Simulation/GuestPrefab.prefab")]\n'
lines[246] = '            bringFoodBtnText.text = "Bring Food";\n'
lines[821] = '                            heldFoodObj.transform.localPosition = new Vector3(0.5f, -0.3f, 0.8f);\n'
lines.insert(822, '                        }\n')

with open(r'C:\Unity\Block\Assets\Scripts\Simulation\SimulationRunner.cs', 'w', encoding='utf-8') as f:
    f.writelines(lines)
