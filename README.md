# Comparing First- and Third-Person Views for Displaying Visual Cues in Drone-Based Warehouse Inventory Verification

A Unity simulator in which a pilot flies an inventory drone down a narrow warehouse aisle and scans six QR codes, watching a first-person view (FPV) and a third-person view (TPV) side by side. A concentric-ring **visual cue (VC)** around the drone warns when an obstacle is within 30 cm (outer ring thickens) or 15 cm (inner ring turns red). Four interfaces differ only in which view shows the cue. Background, theory and the full results are in the final presentation; this README documents the simulator and the data.

<p align="center">
  <img src="docs/media/screenshots/ring_states.jpg" width="860" alt="Ring cue in the warning state (outer ring thick) and danger state (inner ring red), shown in both the FPV and the TPV">
</p>

## Contents

- [The four interfaces](#the-four-interfaces)
- [Study in brief](#study-in-brief)
- [Data](#data)
  - [Folder layout](#folder-layout)
  - [Condition order](#condition-order)
  - [Naming and anonymisation](#naming-and-anonymisation)
  - [Common conventions](#common-conventions)
  - [trial_summary.csv](#trial_summarycsv-one-row-per-trial)
  - [Per-trial files](#per-trial-files)
  - [How the main measures are derived](#how-the-main-measures-are-derived)
  - [Known deviations and data notes](#known-deviations-and-data-notes)
- [Running the simulator](#running-the-simulator)
- [Repository layout](#repository-layout)

## The four interfaces

| Condition | Cue in FPV | Cue in TPV |
|---|:---:|:---:|
| Basic | off | off |
| FPVVC | on | off |
| TPVVC | off | on |
| BothVC | on | on |

Each clip is a 10-second excerpt; click it to open the full trial (about 3 minutes).

| Basic | FPVVC |
|:---:|:---:|
| [![Basic condition](docs/media/videos/Basic_preview.gif)](docs/media/videos/Basic.mp4) | [![FPVVC condition](docs/media/videos/FPVVC_preview.gif)](docs/media/videos/FPVVC.mp4) |
| **TPVVC** | **BothVC** |
| [![TPVVC condition](docs/media/videos/TPVVC_preview.gif)](docs/media/videos/TPVVC.mp4) | [![BothVC condition](docs/media/videos/BothVC_preview.gif)](docs/media/videos/BothVC.mp4) |

## Study in brief

- **Design.** Within subjects; 8 participants (4 women, 4 men), one trial per condition, Latin-square order.
- **Task.** Take off, fly the aisle around the shelves and a central pillar, and scan all six QR codes in any order. Entering a code's 30 cm detection sphere opens an alignment square in the FPV and hides the rings; holding the code in the square for 1.5 s scans it.
- **Apparatus.** RTX 4060 PC, 24-inch 1920 × 1080 monitor, Xbox controller; Unity 2022.3.23f1 with ZXing.Net.
- **Measures.** Obstacle-avoidance and alignment time per segment, warning-zone time, 15 cm entries, path length, NASA-TLX and SUS (defined under [How the main measures are derived](#how-the-main-measures-are-derived)).
- **Main finding.** The TPV cue significantly improved usability (SUS, F(1, 7) = 14.89, p = .006). Other differences were trends only; BothVC had the least warning-zone time and workload. All 32 trials were completed without a collision.

## Data

All logs and the per-trial summary are in [`Raw data/`](Raw%20data/). It covers 8 participants × 4 conditions = **32 trials**, all completed (6 of 6 targets scanned): the simulator's logs for every trial, plus one summary table that joins the logs with the questionnaire answers.

### Folder layout

```
Raw data/
├── trial_summary.csv        ← 32 rows: per-trial measures + NASA-TLX + SUS
├── P01/
│   ├── Basic_QRLayout_1/
│   │   └── Trial_01/
│   │       ├── trajectory.csv          ← position and heading every frame
│   │       ├── events.csv              ← take-off, scans, zone entries, landing
│   │       ├── warning_zones.csv       ← every stay in the 30 cm / 15 cm zones
│   │       ├── collisions.csv          ← physical contacts (none occurred)
│   │       ├── qr_search_segments.csv  ← time and path from one target to the next
│   │       ├── scans.csv               ← every detection-sphere visit and scan timing
│   │       ├── session_info.json       ← settings and target positions
│   │       └── summary.json            ← trial totals
│   ├── FPVVC_QRLayout_3/Trial_01/…
│   ├── TPVVC_QRLayout_2/Trial_01/…
│   └── BothVC_QRLayout_4/Trial_01/…
├── P02/ …
└── P08/ …
```

The path is `<participant>/<condition>_<QR layout>/Trial_<NN>/`.

| Part | Values | Meaning |
|---|---|---|
| `<participant>` | `P01`–`P08` | Anonymous participant ID |
| `<condition>` | `Basic`, `FPVVC`, `TPVVC`, `BothVC` | Where the ring cue was shown (see [the four interfaces](#the-four-interfaces)) |
| `<QR layout>` | `QRLayout_1`–`QRLayout_4` | Which of the four target arrangements was used |
| `Trial_<NN>` | `Trial_01` (one case `Trial_02`) | Attempt number in that folder; see [notes](#known-deviations-and-data-notes) |

Total size is about 87 MB; `trajectory.csv` (3–6 MB each) makes up most of it.

### Condition order

Each participant flew the four conditions in a Latin-square order, each with a different QR layout (L1–L4). The `order` and `layout` columns of `trial_summary.csv` record this.

| Participant | 1st | 2nd | 3rd | 4th |
|---|---|---|---|---|
| P01 | Basic · L1 | TPVVC · L2 | FPVVC · L3 | BothVC · L4 |
| P02 | FPVVC · L2 | BothVC · L1 | Basic · L4 | TPVVC · L3 |
| P03 | TPVVC · L4 | Basic · L3 | BothVC · L2 | FPVVC · L1 |
| P04 | BothVC · L3 | FPVVC · L4 | TPVVC · L1 | Basic · L2 |
| P05 | Basic · L1 | FPVVC · L2 | TPVVC · L3 | BothVC · L4 |
| P06 | FPVVC · L2 | BothVC · L1 | Basic · L4 | TPVVC · L3 |
| P07 | TPVVC · L4 | Basic · L3 | BothVC · L2 | FPVVC · L1 |
| P08 | BothVC · L3 | FPVVC · L4 | TPVVC · L1 | Basic · L2 |

### Common conventions

| Convention | Detail |
|---|---|
| Coordinates | Unity world space, in metres, Y up. **X** runs across the aisle (negative = left shelf, positive = right shelf). **Z** runs along the aisle, from the take-off point near Z = 0 towards the far end. **Y** is height above the floor. |
| Aisle geometry | Shelf fronts at X = ±0.80 m, shelves from Z = 0.3 to 4.5 m, a 0.3 × 0.3 m pillar centred at X = 0, Z = 2.4 m, walls at X = ±1.2 m. QR codes sit on the shelf fronts at X = ±0.788 m. |
| `EulerY` | Yaw of the FPV camera in degrees, 0–360. 0° faces +Z (down the aisle); 90° faces +X. |
| `Timestamp`, `*_time` | Local wall-clock time with milliseconds and UTC offset, e.g. `2026-12-14T19:26:57.307+08:00`. |
| `ElapsedSeconds`, `ElapsedMs`, `*_t_ms` | Time since the session started (the scene entered Play mode), in seconds or milliseconds. All files of one trial share this time base. |
| `MissionPhase` | `BeforeStart` (take-off and hovering before the experimenter pressed Space), `Running` (the scanning mission), `Finished` (after the sixth scan, while the drone lands). Unless stated otherwise, analyses use `Running` only. |
| Booleans | `1` = true, `0` = false. |
| Empty cells | The value does not apply to that row (e.g. scan timings on a zone visit that did not end in a scan). |

### trial_summary.csv: one row per trial

One row per participant × condition (32 rows), sorted by participant and condition. It was produced from the logs below and the questionnaire spreadsheet, and is the table the statistics were run on.

**Identification**

| Column | Meaning |
|---|---|
| `id` | Participant, `P01`–`P08` |
| `condition` | `Basic`, `FPVVC`, `TPVVC` or `BothVC` |
| `order` | Position of this trial in the participant's session, 1–4 |
| `layout` | QR layout used, `QRLayout_1`–`QRLayout_4` |
| `session` | `session_id` of the trial; matches `session_info.json` |

**Main measures** (used in the analysis)

| Column | Unit | Meaning |
|---|---|---|
| `avoid_s` | s | Mean **obstacle-avoidance time** per target: `avoid_total_s` ÷ 6 |
| `align_s` | s | Mean **alignment time** per target: `align_total_s` ÷ 6 |
| `warn_s` | s | **Cumulative time inside the 30 cm warning zone** during the mission (`outer_s` + `inner_s`) |
| `entries15` | count | **Entries into the 15 cm danger zone** during the mission (near-collisions) |
| `path_m` | m | 3-D flight path length during the mission |
| `TLX` | 0–100 | Weighted NASA-TLX score (lower = less workload) |
| `SUS` | 0–100 | System Usability Scale score (higher = more usable) |
| `RTLX` | 0–100 | Raw (unweighted) NASA-TLX: mean of the six ratings |

**Supporting values from the logs**

| Column | Unit | Meaning |
|---|---|---|
| `start_ms`, `end_ms` | ms | Mission start (Space pressed) and end (sixth scan), since session start |
| `mission_s` | s | Mission duration, `end_ms − start_ms` |
| `avoid_total_s` | s | Mission time not spent aligning: `mission_s − align_total_s` |
| `align_total_s` | s | Sum over the six targets of the time from the scan square opening to the successful scan |
| `outer_s` | s | Time with the nearest obstacle between 15 and 30 cm (outer ring warning) |
| `inner_s` | s | Time with the nearest obstacle within 15 cm (inner ring danger) |
| `xz_m` | m | Horizontal (X–Z) path length during the mission |
| `logged_warn_s` | s | Warning time as computed in `summary.json`; a cross-check of `warn_s` |
| `frames` | count | Trajectory samples recorded during the mission |

**NASA-TLX responses** (Hart & Staveland, 1988)

| Column | Meaning |
|---|---|
| `tlx_original_id` | Participant number typed on the questionnaire form (one P02 entry was typed as 3; see notes) |
| `tlx_row` | Row of this response in the questionnaire export, for tracing |
| `mental`, `physical`, `temporal`, `performance`, `effort`, `frustration` | Rating of each dimension, 0–100 (higher = more demand; for `performance`, higher = worse self-rated performance) |
| `w_mental` … `w_frustration` | Weight of each dimension: how often it was chosen in the 15 pairwise comparisons, 0–5; the six weights sum to 15 |
| `pair1`–`pair15` | The dimension the participant judged more important in each of the 15 pairwise comparisons (`Mental`, `Physical`, `Temporal`, `Performance`, `Effort`, `Frustration`), in the order of the form |

`TLX` = Σ(rating × weight) ÷ 15. `RTLX` = mean of the six ratings.

**SUS responses** (Brooke, 1996)

| Column | Meaning |
|---|---|
| `SUS1`–`SUS10` | Answers to the ten SUS statements, 1 = strongly disagree … 5 = strongly agree |

`SUS` = 2.5 × [Σ(odd items − 1) + Σ(5 − even items)].

### Per-trial files

#### trajectory.csv

One row per rendered frame for the whole session (75–165 rows per second, depending on the frame rate). Positions are those of the **FPV camera**, which is mounted 8.5 cm above and 5 cm ahead of the drone's centre.

| Column | Unit | Meaning |
|---|---|---|
| `Timestamp` | – | Wall-clock time of the frame |
| `ElapsedSeconds` | s | Time since session start |
| `Frame` | – | Unity frame number |
| `PositionX`, `PositionY`, `PositionZ` | m | FPV camera position |
| `EulerY` | ° | Yaw (heading) |
| `VCCondition` | – | Condition active in that frame |
| `MissionPhase` | – | `BeforeStart`, `Running` or `Finished` |
| `IsFlying` | 0/1 | 1 once the drone has taken off |
| `CameraAdjusted` | 0/1 | 1 if the camera guard pushed the camera out of a surface in that frame (0 in all trials) |
| `QRSearchSegment` | 0–6 | Search segment in progress (see [qr_search_segments.csv](#qr_search_segmentscsv)); 0 before the mission |

#### events.csv

One row per discrete event, in time order.

| Column | Meaning |
|---|---|
| `Timestamp` | Wall-clock time |
| `Classification` | Event type (table below) |
| `Position X`, `Position Y`, `Position Z` | FPV camera position when the event happened, m |
| `EulerY` | Yaw, ° |
| `ElapsedMs` | Time since session start, ms |
| `MissionPhase` | Phase when the event happened |
| `VCCondition` | Condition |

| `Classification` | Meaning |
|---|---|
| `TakingOff` | The pilot pressed LB; the drone starts to climb to its 1.0 m hover |
| `MissionStart` | The experimenter pressed Space; targets appear and timing starts |
| `QRSearchSegmentStart: N` | Search segment N begins (mission start, or right after the previous scan) |
| `ScanZoneEnter: QRn` / `ScanZoneExit: QRn` | The drone entered or left the 30 cm detection sphere of QR n |
| `DuplicateScanZoneEnter: QRn` | The drone entered the sphere of a QR that had **already** been scanned |
| `ScanSquareShown(RingsHidden): QRn` | The alignment square opened (and the rings were hidden) because of QR n |
| `QRScanned: QRn` | QR n was scanned successfully |
| `ScanSquareHidden(RingsRestored)` | The square closed and the rings came back |
| `WarningZoneEnter: 30cm` | A warning episode started: an obstacle came within 30 cm |
| `WarningZoneChange: 15cm` / `WarningZoneChange: 30cm` | Within an episode, the obstacle came within 15 cm, or moved back out to 15–30 cm |
| `WarningZoneExit` | The episode ended: no obstacle within 30 cm |
| `Enter30cm`, `Exit30cm`, `Enter15cm`, `Exit15cm` | The same idea from the simulator's older ray-cast detector, kept for completeness. It samples differently, so its counts differ slightly; **use `warning_zones.csv` for analysis** |
| `Landing: MissionEnd` | Automatic landing after the sixth scan |
| `Landing: InputHeldTooLong` | Forced descent because one stick direction was held for more than 5 s (happened twice; see notes) |

#### warning_zones.csv

One row per stay in one warning level. An **episode** starts when an obstacle first comes within 30 cm of the drone and ends when none is within 30 cm; an episode that reaches the 15 cm danger zone is split into several rows that share the same `episode_id`. The zones use the same test as the ring cue (a horizontal circle around the drone, checked against every object tagged as an obstacle), so they are recorded in every condition, including Basic, where the rings are not shown.

| Column | Unit | Meaning |
|---|---|---|
| `episode_id` | – | Episode number, from 1 |
| `level` | – | `30cm` (obstacle between 15 and 30 cm, outer ring warning) or `15cm` (within 15 cm, inner ring danger) |
| `enter_t_ms`, `exit_t_ms` | ms | Start and end of this row's stay |
| `duration_ms` | ms | `exit_t_ms − enter_t_ms` |
| `enter_time` | – | Wall-clock start time |
| `mission_phase` | – | Phase at entry |
| `vc_condition` | – | Condition |
| `qr_search_segment` | – | Segment in progress at entry |
| `enter_x`, `enter_y`, `enter_z` | m | Drone position at entry |
| `nearest_obstacle` | – | `Shelf_Left`, `Shelf_Right` or `Pillar` |

#### collisions.csv

One row per physical contact between the drone body and an obstacle (shelves, pillar, walls); contacts less than 100 ms apart are merged. **No collision happened in any trial, so every file holds only the header.**

| Column | Unit | Meaning |
|---|---|---|
| `collision_id` | – | Number, from 1 |
| `object`, `part` | – | Obstacle hit and the part of it |
| `start_t_ms`, `end_t_ms`, `contact_duration_ms` | ms | Contact interval |
| `start_time` | – | Wall-clock start |
| `impact_speed_mps` | m/s | Relative speed at impact |
| `contact_x`, `contact_y`, `contact_z` | m | Contact point |
| `mission_phase`, `vc_condition`, `qr_search_segment` | – | Context |

#### qr_search_segments.csv

The mission is split into six **search segments**: segment 1 runs from mission start to the first successful scan, segment N from scan N − 1 to scan N. Each row describes how the pilot got from one target to the next.

| Column | Unit | Meaning |
|---|---|---|
| `segment` | – | 1–6 |
| `qr_id` | – | The QR scanned at the end of the segment (participants could scan in any order) |
| `completed` | 0/1 | 1 if the segment ended with a scan (1 in all trials) |
| `start_t_ms`, `end_t_ms`, `duration_ms` | ms | Segment interval |
| `path_length_3d_m` | m | Distance flown in 3-D, summed over trajectory samples |
| `path_length_xz_m` | m | Horizontal distance flown |
| `samples` | – | Trajectory samples in the segment |
| `collisions` | – | Collisions in the segment |
| `warning_episodes` | – | Warning episodes that started in the segment |
| `scan_zone_entries` | – | Entries into any QR's detection sphere in the segment |

#### scans.csv

One row per **visit** to a QR's 30 cm detection sphere (entering and leaving it once). The scan columns are filled only on the visit during which that QR was scanned; other visits leave them empty.

**Visit columns**

| Column | Unit | Meaning |
|---|---|---|
| `qr_id` | – | QR whose sphere was entered, 1–6 |
| `visit_index` | – | Visit number for this QR, from 1 |
| `enter_t_ms`, `exit_t_ms`, `dwell_ms` | ms | Visit interval and length |
| `enter_time` | – | Wall-clock entry time |
| `is_duplicate_visit` | 0/1 | 1 if the QR had already been scanned when the drone entered: a wasted return |
| `qr_search_segment` | – | Segment in progress |
| `scanned` | 0/1 | 1 if this visit ended in the scan of this QR |

**Scan columns** (only where `scanned` = 1)

| Column | Unit | Meaning |
|---|---|---|
| `scan_order` | – | 1st … 6th scan of the mission |
| `trigger_zone_qr_id` | – | QR whose sphere opened the alignment square |
| `square_shown_t_ms` | ms | Alignment square opened |
| `rings_hidden_t_ms` | ms | Rings hidden (same moment as the square) |
| `first_decode_t_ms` | ms | First frame in which any QR was decoded inside the square |
| `align_start_t_ms` | ms | Start of the uninterrupted 1.5 s decode that produced the scan |
| `success_t_ms` | ms | Scan confirmed |
| `scan_duration_ms` | ms | **Alignment time**: `success_t_ms − square_shown_t_ms` |
| `shown_to_first_decode_ms` | ms | Time to get the code into the square: `first_decode_t_ms − square_shown_t_ms` |
| `align_hold_ms` | ms | `success_t_ms − align_start_t_ms` (≈ 1.5 s by design) |
| `wrong_decodes` | – | Decodes of a different or already-scanned QR during the scan |
| `align_resets` | – | How many times the 1.5 s hold restarted because decoding lapsed for more than 0.5 s |

**Last column**

| Column | Meaning |
|---|---|
| `repeated_search` | 1 on every row of a QR whose sphere was re-entered after it had been scanned |

#### session_info.json

Settings and set-up of the trial.

| Key | Meaning |
|---|---|
| `session_id` | Unique ID: `<date>_<time>_<ms>_<random>` |
| `participant` | `P01`–`P08` |
| `session_folder` | Path of the trial inside this folder |
| `start_time` | Wall-clock time the session started |
| `scene`, `unity_version` | `AR_Final`, `2022.3.23f1` |
| `session_duration_ms` | Whole session length, including take-off and landing |
| `qr_layout_index`, `qr_layout_name` | Layout used |
| `vc_condition_at_mission_start`, `vc_condition_now` | Condition when Space was pressed and at the end (always identical: the menu locks at Space) |
| `settings` | Zone radii (0.30 and 0.15 m), detection radius (0.30 m), QR size (0.10 m), required hold (1.5 s), collision definition and merge window (100 ms) |
| `qr_targets` | The six targets of the layout: `qr_id`, position `x`, `y`, `z` (m), detection radius, size |
| `time_base` | Reminder that every `*_t_ms` counts from session start |

#### summary.json

The trial's totals, computed by the simulator when the session closed.

| Key | Meaning |
|---|---|
| `session_id`, `participant`, `session_folder`, `session_duration_ms` | As in `session_info.json` |
| `mission` | `qr_layout`, `vc_condition_at_start`, `start_t_ms`, `end_t_ms`, `duration_ms`, `completed`, `targets_total`, `targets_scanned` |
| `collisions` | `total`, `during_mission`, `total_contact_ms`, `by_object` (all 0 in this study) |
| `boundary_violations` | Times the drone was pushed back at the flight boundary (all 0) |
| `warning_zones` | For `all_session` and `during_mission`: number of `episodes`, `total_ms`, `mean_episode_ms`, and for each level (`zone_30cm_only`, `zone_15cm`) `count`, `total_ms`, `mean_ms`, `max_ms` |
| `qr_search` | `segments_completed`, total 3-D and horizontal path length, and the six `segments` (as in `qr_search_segments.csv`) |
| `scans` | `count`, `mean_scan_duration_ms`, `total_scan_duration_ms`, `targets_with_repeated_search`, and per scan: `order`, `qr_id`, `scan_duration_ms`, `align_hold_ms`, `duplicate_zone_entries`, `repeated_search` |
| `scan_zones` | `entries_total`, `mean_dwell_ms`, and per QR: entries, entries before it was scanned, duplicate entries, mean / total / max dwell |

### How the main measures are derived

| Measure (paper) | Column in `trial_summary.csv` | From the logs |
|---|---|---|
| Obstacle-avoidance time per segment | `avoid_s` | (`mission.duration_ms` − Σ `scan_duration_ms`) ÷ 6, in s. The time between targets that is not spent aligning: from one successful scan until the next scan square opens |
| Alignment time per segment | `align_s` | Mean `scan_duration_ms` of the six scans, in s: from the square opening to the scan |
| Cumulative 30 cm warning time | `warn_s` | Warning-zone time between mission start and end, in s (`warning_zones.during_mission.total_ms` in `summary.json`; the sum of the `warning_zones.csv` rows inside the mission window) |
| 15 cm entries (near-collisions) | `entries15` | Number of `warning_zones.csv` rows with `level` = `15cm` during the mission |
| Flight path length | `path_m` | `qr_search.total_path_length_3d_m` |
| Workload | `TLX` | Weighted NASA-TLX, from the questionnaire |
| Usability | `SUS` | SUS score, from the questionnaire |

## Running the simulator

1. Install **Unity 2022.3.23f1** and add this repository as a project.
2. Open `Assets/Scenes/AR_Final.unity` (`0_Practice.unity` is a practice scene).
3. Enter the participant name on the **QRScanMissionManager** component; the mission cannot start without it.
4. In Play mode, pick the condition and the QR layout from the two menus at the top.
5. The pilot takes off with **LB**; the experimenter presses **Space** to lock the menus and start the mission. It ends, and the drone lands, after the sixth scan.

| Control | Action |
|---|---|
| LB / RB | Take off / land |
| Left stick | Climb and descend (up / down), yaw (left / right) |
| Right stick | Move forward, back, left and right |
| Space (experimenter) | Start the mission |

Logs are written to `Logs/<participant>/<condition>_<layout>/Trial_NN/` (ignored by git). `Raw data/` holds copies of these logs, renamed as described in [Naming and anonymisation](#naming-and-anonymisation).

## Repository layout

| Path | Contents |
|---|---|
| `Assets/Scenes/` | `AR_Final.unity` (study scene), `0_Practice.unity` |
| `Assets/Scripts/` | Drone control, ring cue, logging (`OutofRangeLogger`, `FlightCsvWriter`, `SessionMetrics/`) |
| `Assets/Scripts/QRMission/` | Shelves, QR targets, layouts and the scanning mission |
| `Assets/QRImages/`, `Assets/Plugins/` | QR code images and the ZXing.Net decoder |
| `Raw data/` | Study data (documented in [Data](#data)) |
| `docs/media/` | Screenshots, condition videos and figures used in this README |
| `Packages/`, `ProjectSettings/` | Unity project configuration |
