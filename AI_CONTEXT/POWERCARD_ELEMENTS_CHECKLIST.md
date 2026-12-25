# Power Cards: Earth, Air, Water (+ Thermal row) Checklist

**Phase 2 done - waiting for user approval** (Dec 24, 2026)

## 1.0 Inventory
- [x] PowerCard is inside LevelCore.prefab. No scene or prefab overrides its Cards list. Exactly one in test.unity.
- [x] GravityFlipAction and GlideAction are linked. Keys read from the bindings: Enter / B, Space / A, Tab / LT, Backspace / Y.
- [x] test.unity did not exist on this branch: created as a copy of W1_L10 (user's choice), level number 1/16, Use Saved Powers OFF.

## 1.1 Data
- [x] PowerCard_SeismicDrop, PowerCard_VortexLift, PowerCard_OsmoticShift
- [x] PowerCard_ThermalBurst: row 2 only
- [x] Optional Warning Colour (approved): yellow on the 3 new cards, Ion and Thermal unchanged
- [x] Row labels auto-size 24-31: VAPOR CONDENSATION becomes 28.5, 13 px from its pill. The others stay at 31

## 1.2 Rigs
- [x] 3 diagram ball shaders + 9 materials
- [x] Rig_SeismicDrop, Rig_VortexLift, Rig_OsmoticShift

## 1.3 Assets
- [x] Compile: 0 errors, 0 new warnings from the cards
- [x] Builder menu run (user clicked the dialog)

## 1.4 Test (Play mode, test.unity)
- [x] Earth x 38, Air x 46.5, Water x 50.5 gates
- [x] Earth, Air, Water, Thermal cards open on their gate: texts, 10 %, animated while frozen, Jump closes without a jump
- [x] Thermal shows its 2 rows. Ion looks the same (opened by code: test.unity has no Base gate)
- [x] Play mode off, Always Show OFF, "card seen" saves restored (only Fire = 1, as before)

## Phase 2 (new session)
- [x] PowerCard prepares rigs at Start only for gates in the scene whose card is not seen. Any other rig is made when its card opens
- [x] Air rig: the wind wisps stay clear of the DOUBLE JUMP label (18 loops measured, closest 0.14 units)
- [x] 5 cards tested once in test.unity, W1_L01 (no gate) makes 0 rigs
- [x] The 3 "TEST ElementGate" objects stay in test.unity (user's choice)
