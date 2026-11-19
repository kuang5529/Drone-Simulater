# Drone-Simulater

HCI final project — DroneSimulator ARUnified.

Unity drone obstacle-avoidance simulator with simultaneous FPV and TPV views.

## Open the project

1. Install Unity **2022.3.23f1** through Unity Hub.
2. Add this repository root as a Unity project. Allow Unity to restore packages and regenerate `Library/`.
3. Open `Assets/Scenes/AR_Conditions.unity` and enter Play Mode.

The AR condition dropdown selects **Basic**, **FPVAR**, **TPVAR**, or **BothAR**. The separate layout dropdown selects the obstacle arrangement. `Assets/Scenes/0_Practice.unity` is the practice scene.

## Controls

| Action | Keyboard | XInput controller |
| --- | --- | --- |
| Take off / land | T / L | LB / RB |
| Ascend / descend | W / S | Left stick vertical |
| Yaw | A / D | Left stick horizontal |
| Forward / backward | Up / Down arrows | Right stick vertical |
| Strafe | Left / Right arrows | Right stick horizontal |
| Start the formal task | Space | Keyboard required |

## Recording

Event timestamps include milliseconds and a UTC offset. A separate `*_Trajectory.csv` records FPV world position, quaternion, Euler angles, frame number, elapsed seconds, AR condition, and mission phase every frame after camera correction.

The default output folder is `C:\Drone\Simulator_outofRangeLogger`; change **Base Folder Path** on the `OutofRangeLogger` component if needed. Flight recordings are local data and should not be committed. Authored obstacle and target-layout CSV files under `Assets/logger/` are source assets and are committed.

See [README_AR_Conditions.md](README_AR_Conditions.md) for the Chinese configuration and implementation notes.

## Repository contents and validation

Commit `Assets/` (including `.meta` files), `Packages/`, and `ProjectSettings/`. Unity caches, IDE projects, local settings, builds, and the nested extracted project copy are excluded.

C# compilation and the independent CSV writer checks have passed. Unity Play Mode, shader compilation, and visual validation remain pending because automated Editor startup encountered a licensing IPC failure. Obstacle CSV loading currently uses `Assets/` relative paths, so standalone build data packaging is not yet implemented.
