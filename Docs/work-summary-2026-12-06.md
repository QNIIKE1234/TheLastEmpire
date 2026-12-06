# สรุปบันทึกการพัฒนาเกม (Work Summary) - 6 ธันวาคม 2026

เอกสารฉบับนี้รวบรวมความคืบหน้าการพัฒนาโปรเจกต์ **The Last Empire** ประจำวันที่ 6 ธันวาคม 2026 บน Branch `main` ครอบคลุมการยกเครื่องระบบ **อุปกรณ์ต่อสู้กลางคืน (Night Combat Gear & `NightVision_HUD`)**, **ไฟฉายฉายพื้นทรงกรวย + Co-op Sync**, **แว่น `Thermal Bio-Visor` แบบ Red 3D Enemy Outliner ทะลุความมืด**, **พลุสัญญาณ 3D บนฟ้าจำกัดเวลา 2 นาทีเฉพาะแมพ**, รวมถึงการแก้บั๊ก **QuickSlot Co-op**, **ล้างคราบเลือดเมื่อเปลี่ยนแมพ**, **VFX 2D แบบ Pooled**, และ **อัปเดตตัวละคร NPC ค่ายผู้รอดชีวิต**

---

## สารบัญระบบที่พัฒนาและอัปเดตล่าสุด
1. [แว่น Night Vision Goggles — เลนส์วงรี (4 มุมมืด) & การมองเห็นกลางคืนที่คมชัด](#1-แว่น-night-vision-goggles--เลนส์วงรี-4-มุมมืด--การมองเห็นกลางคืนที่คมชัด)
2. [ระบบพลังงาน `NightVision_HUD` (100/100), ปุ่ม `ACTIVE`/`REMOVE` ในกระเป๋า และปุ่มย่อ/ขยาย `HideHudButton`](#2-ระบบพลังงาน-nightvision_hud-100100-ปุ่ม-activeremove-ในกระเป๋า-และปุ่มย่อขยาย-hidehudbutton)
3. [ไฟฉาย `Tactical Flashlight` — ลำแสง 3D ฉายลงพื้นข้างหน้า & Co-op Sync](#3-ไฟฉาย-tactical-flashlight--ลำแสง-3d-ฉายลงพื้นข้างหน้า--co-op-sync)
4. [แว่น `Thermal Bio-Visor` — Red 3D Enemy Outliner ทะลุความมืดและสิ่งกีดขวาง](#4-แว่น-thermal-bio-visor--red-3d-enemy-outliner-ทะลุความมืดและสิ่งกีดขวาง)
5. [พลุสัญญาณ `Signal Flare` — แสงแดง 3D จากท้องฟ้า 2 นาทีเฉพาะแมพ (ไม่มีฟิลเตอร์แดงทับจอ)](#5-พลุสัญญาณ-signal-flare--แสงแดง-3d-จากท้องฟ้า-2-นาทีเฉพาะแมพ-ไม่มีฟิลเตอร์แดงทับจอ)
6. [Combat VFX, QuickSlot Co-op, ล้างเลือดบนพื้น และ NPC ค่ายผู้รอดชีวิต](#6-combat-vfx-quickslot-co-op-ล้างเลือดบนพื้น-และ-npc-ค่ายผู้รอดชีวิต)
7. [สรุปผลตรวจสอบ Multiplayer / Co-op Network Isolation & Win64 Compile](#7-สรุปผลตรวจสอบ-multiplayer--co-op-network-isolation--win64-compile)
8. [ยกเครื่อง Performance `Gameplay_3D` สู่ 60 FPS & ขยายรัศมีไฟฉาย `+25%`](#8-ยกเครื่อง-performance-gameplay_3d-สู่-60-fps--ขยายรัศมีไฟฉาย-25)
9. [แต่งฉากเมืองร้าง Post-Apocalyptic, World-Space Weathering, แก้โมเดลกระสอบทราย & ค่ายผู้รอดชีวิตสะอาดไร้หมอก](#9-แต่งฉากเมืองร้าง-post-apocalyptic-world-space-weathering-แก้โมเดลกระสอบทราย--ค่ายผู้รอดชีวิตสะอาดไร้หมอก)
10. [ระบบฝุ่นและเศษใบไม้/กระดาษปลิวตามลม 3 ชั้น + ความมืดในบ้านร้างตอนกลางคืนเท่าข้างนอก](#10-ระบบฝุ่นและเศษใบไม้กระดาษปลิวตามลม-3-ชั้น--ความมืดในบ้านร้างตอนกลางคืนเท่าข้างนอก)
11. [โมเดลกองไฟ Low-Poly ใหม่ + Multi-Source Vision (กองไฟ + โคมไฟ/ตะเกียง 50%) + Hoodie Boy Portrait](#11-โมเดลกองไฟ-low-poly-ใหม่--multi-source-vision-กองไฟ--โคมไฟตะเกียง-50--hoodie-boy-portrait)
12. [หน้าต่างคู่มือเอาตัวรอด `GuideBook` HUD บนหน้า Gameplay (`[G] GUIDE`)](#12-หน้าต่างคู่มือเอาตัวรอด-guidebook-hud-บนหน้า-gameplay-g-guide)

---

## 1. แว่น Night Vision Goggles — เลนส์วงรี (4 มุมมืด) & การมองเห็นกลางคืนที่คมชัด

ปรับปรุง [`NightDarknessOverlay.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/NightDarknessOverlay.shader), [`DayNightManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/DayNightManager.cs), และ [`AtmosphericLightingController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/AtmosphericLightingController.cs):

* **เลนส์วงรีกลางจอ + 4 มุมมืดเหมือนใส่แว่นจริง (`nvgCornerMask`)**:
  - พื้นที่ด้านในเลนส์วงรีลบหมอกมืดกลางคืน 100% พร้อมโทนเขียวบางใส (`alpha = 0.045`) และเส้น Scanline ละเอียด ไม่ขุ่นบังฉาก 3D
  - มุมทั้ง 4 ด้านนอกกรอบเลนส์คงความมืดสีดำ (`alpha = 0.94`) โดย HUD หลักยังคมชัดอยู่ด้านบน
* **เพิ่มความสว่าง 3D จริงตอนใส่ NVG**:
  - `DayNightManager` ปรับ `RenderSettings.ambientLight`, `Directional Light`, และ `_GlobalAmbientTint` เป็นแสงเขียวคมชัดขณะเปิด NVG
  - `AtmosphericLightingController` ปิดหมอก `RenderSettings.fog` และหมอกพื้น `_groundMistObject` ชั่วคราวขณะใส่ NVG
* **Local 100%**: เห็นเฉพาะผู้สวมใส่เท่านั้น ไม่ส่งขึ้น Network ไปรบกวนหน้าจอเพื่อนร่วมทีม

---

## 2. ระบบพลังงาน `NightVision_HUD` (100/100), ปุ่ม `ACTIVE`/`REMOVE` ในกระเป๋า และปุ่มย่อ/ขยาย `HideHudButton`

สร้าง [`NightVisionHUDController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/NightVisionHUDController.cs) และอัปเดต [`NightCombatItemManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NightCombatItemManager.cs), [`PlayerInventory.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerInventory.cs), [`InventoryUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/InventoryUI.cs), และ [`InventoryItemSlot.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/InventoryItemSlot.cs):

* **รองรับอุปกรณ์สวมใส่กลางคืนครบทั้ง 3 ชิ้น**:
  - **`Night Vision Goggles`**: พลังงาน `100/100` ลดลง 1 หน่วยทุก **4 วินาที** (400 วิ), แถบสีเขียว
  - **`Thermal Bio-Visor`**: พลังงาน `100/100` ลดลง 1 หน่วยทุก **4 วินาที** (400 วิ), แถบสีส้ม
  - **`Tactical Flashlight`**: พลังงาน `100/100` ลดลง 1% ทุก **6 วินาที** (600 วิ), แถบสีทอง
* **ระบบปุ่มในกระเป๋า `ACTIVE` / `REMOVE`**:
  - กด **`ACTIVE`** เพื่อสวมใส่และเปิดแผง `NightVision_HUD` (ไอเทมยังคงอยู่ในกระเป๋าและขึ้นสถานะ `[ON]` จนกว่าแบตจะหมด `0/100`)
  - กด **`REMOVE`** ซ้ำเพื่อถอดอุปกรณ์ออก ปิดเอฟเฟกต์ และปิดแผง `NightVision_HUD` ทันที (จำแบตที่เหลือไว้เมื่อนำมาใส่ใหม่ และถอดอัตโนมัติหากโยนของทิ้ง/เก็บเข้าคลัง)
  - ไอเทมใช้ครั้งเดียว (`Signal Flare`, `UV Flashbang`) เปลี่ยนปุ่มเป็น **`USE`**
* **ปุ่มพักไฟ `OFF`/`ON` และปุ่มย่อ/ขยาย `HideHudButton`**:
  - ปุ่ม `OFF`/`ON` บนแผงใช้หยุด/เปิดพลังงานชั่วคราวเพื่อประหยัดแบต
  - ปุ่ม **`HideHudButton`** เลื่อน `Panel` ออกไปทางขอบขวา `+420px` (เหลือแท็บลูกศร 50px ชิดขอบขวา) พร้อมหมุนปุ่มเป็น `Z = 90` และกดซ้ำเพื่อเลื่อนกลับตำแหน่งเดิม + หมุนกลับ `Z = 270`

---

## 3. ไฟฉาย `Tactical Flashlight` — ลำแสง 3D ฉายลงพื้นข้างหน้า & Co-op Sync

ปรับปรุง [`NightCombatItemManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NightCombatItemManager.cs), [`NightDarknessOverlay.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/NightDarknessOverlay.shader), [`PlayerController.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/PlayerController.NetHook.cs), และ [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs):

* **3D `SpotLight` แท้ฉายลงพื้นเป็นทรงกรวยต่อเนื่องจากตัวละคร**: วาง `SpotLight` ที่ `(0, 0.80, -0.45)`, มุมก้ม `12°`, `spotAngle = 56°`, `innerSpotAngle = 22°`, `intensity = 44`, `range = 16m` ทำให้รอยแสงบนพื้นแผ่เป็นทรงกรวยพุ่งจากหน้าตัวละครไปข้างหน้าโดยตรง ไม่มีช่องว่างมืดและไม่มีแผ่น Mesh สีขุ่น
* **ระบบแบตต่ำ (`< 25%` ลดระยะ `-25%`)**: เมื่อ `FlashlightEnergy < 25` ลดระยะกรวยเจาะหมอก (`0.72 -> 0.54`), ลดระยะ 3D `SpotLight` (`16m -> 12m`), ลดความสว่าง (`78%`), และลดระยะจับศัตรู/เปิดโปงเอเลี่ยนล่องหน (`14m -> 10.5m`)
* **เจาะรูหมอกความมืดทรงกรวยใสสะอาด**: `EvaluateFlashlightCone()` ใน `NightDarknessOverlay.shader` ยึดจุดยอดกรวยชิดตัวผู้เล่น (`0.012`) ให้ขอบกรวยตรงกับลำแสง 3D บนพื้นพอดี
* **Co-op Teammate Flashlight Sync**: ซิงก์สถานะ `isFlashlightOn` + `aimDirection` ผ่าน `NetworkPlayerBridge` ให้เพื่อนร่วมทีมในแมพเดียวกันเห็นทั้ง 3D `SpotLight` และลำแสงกรวยเจาะหมอกความมืด (`_GlobalRemoteFlashlightPos0/1`) และซ่อนทันทีเมื่ออยู่คนละแมพหรือล้ม

---

## 4. แว่น `Thermal Bio-Visor` — Red 3D Enemy Outliner ทะลุความมืดและสิ่งกีดขวาง

สร้าง Shaders ใหม่ [`ThermalEnemyDepthMask.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/ThermalEnemyDepthMask.shader) และ [`ThermalEnemyOutline.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/ThermalEnemyOutline.shader) (ลงทะเบียนใน [`GraphicsSettings.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/ProjectSettings/GraphicsSettings.asset)) พร้อมปรับปรุง [`CharacterToonOutline.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/CharacterToonOutline.cs), [`NightCombatItemManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NightCombatItemManager.cs), และ [`AlienAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/AlienAI.cs):

* **Red 3D Silhouette Outliner แทนกรอบ 2D เดิม**:
  - ใช้ 2-Pass Layer 31 (`ThermalEnemyDepthMask` ตัดเนื้อด้านใน + `ThermalEnemyOutline` วาดเส้นขอบ 3D สีแดงเรืองแสง `#FF241A` จาก smooth-welded normals)
  - กล้อง `[ThermalOutlineCamera]` (เปิดเฉพาะตอนใส่แว่น, mirror กล้องหลักใน `LateUpdate`) แสดงผลขึ้น `[ThermalOutlineOverlay]` (`sortingOrder = 96` เหนือ `NightDarknessOverlay = 95` และต่ำกว่า `MainHUD = 100`) ทำให้เส้นขอบสีแดงของศัตรูทุกตัวทะลุหมอกมืดและกำแพงได้ 100%
  - ป้องกัน `AlienAI` ไม่ให้ระบบจางตัวของ `AlienInvisible` ไปแตะเส้นขอบ `_ThermalOutline_` และเคลียร์ shell อัตโนมัติเมื่อศัตรูตาย/คืน pool หรือถอดแว่น
* **Local 100%**: เส้นขอบสีแดงแสดงเฉพาะเครื่องผู้ที่สวมใส่ `Thermal Bio-Visor` เท่านั้น

---

## 5. พลุสัญญาณ `Signal Flare` — แสงแดง 3D จากท้องฟ้า 2 นาทีเฉพาะแมพ (ไม่มีฟิลเตอร์แดงทับจอ)

ปรับปรุง [`NightCombatItemManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NightCombatItemManager.cs), [`NightDarknessOverlay.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/NightDarknessOverlay.shader), และ [`CraftingDatabase.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/CraftingDatabase.cs):

* **แสงสีแดงจากท้องฟ้าส่องลงพื้น**: ลบฟิลเตอร์แดงเต็มจอออกจาก `NightDarknessOverlay.shader` เปลี่ยนเป็นดวงพลุ 3D ลอยบนฟ้าพร้อม `SpotLight` ส่องลงพื้นตรงๆ + `PointLight` + วงแสงสีแดงนุ่มบนพื้น (`RedSkyFlareGroundPool`)
* **ทำงาน 2 นาที (`120s`) และผูกเฉพาะแมพนั้นๆ**:
  - เดินเปลี่ยนแมพหรือเข้า-ออกอาคารจะหยุด Coroutine และล้างแสง/วัตถุทันทีแบบ 0-frame carry-over
  - หากเดินกลับเข้าแมพเดิมภายในเวลา 2 นาที จะกู้คืนพลุบนฟ้าตามเวลาที่เหลือจริงแล้วดับหายทันทีเมื่อครบ 2 นาที
* **Stack ได้สูงสุด `99` และลากลง QuickSlot ได้**: ปรับ `maxStackSize: 99` ใน [`ITEM0100_SignalFlare.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/ItemData/ITEM0100_SignalFlare.asset) และเปิดสิทธิ์ใน [`QuickSlotController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/QuickSlotController.cs) ให้ `Signal Flare` (และ `UV Flashbang`) ลากลง QuickSlot 1–5 แสดงจำนวนสแต็ก และกดเลขช่อง + คลิกซ้ายยิงได้ทันที
* **Co-op Sync**: ซิงก์ผ่าน `NetPacketType.NightCombatEffect` เฉพาะเพื่อนที่อยู่ใน `(stageX, stageY, interiorId)` เดียวกัน และแก้ race condition ตอน Client เดินเข้าแมพที่มีพลุค้างอยู่

### กองไฟ `Campfire` เปิดวงสว่างเทียบเท่า Night Vision จากตัวกองไฟเอง
* ปรับ [`CampfireBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/CampfireBuilding.cs), [`Building_Campfire.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Building/Building_Campfire.prefab), และ [`Apoc_Prop_Campfire.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Environment/Apoc_Prop_Campfire.prefab): ขยาย `lightHoleRadius = 0.92` (เทียบเท่าระยะเลนส์ Night Vision) และเพิ่มแสงไฟ 3D จริง (`lightRange = 18m`, `intensity = 5.5–8.0`)
* ปรับ [`NightDarknessController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/NightDarknessController.cs) และ [`NightDarknessOverlay.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/NightDarknessOverlay.shader) ให้เจาะวงสว่างจากตัวกองไฟเองแม้ปิดไฟฉายส่วนตัว พร้อมขยาย Viewport margin (`-1.2..2.2`) ป้องกันวงสว่างดับกระตุกตอนเดินห่างจากกองไฟ

---

## 6. Combat VFX, QuickSlot Co-op, ล้างเลือดบนพื้น และ NPC ค่ายผู้รอดชีวิต

* **QuickSlot & Inventory**: แก้บั๊ก QuickSlot Dual-Controller Split-Brain และการผูก LocalPlayer ใน Co-op ([`QuickSlotController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/QuickSlotController.cs)), ปรับปุ่มเปิดกระเป๋าเป็น `Tab`
* **ล้างคราบเลือดเมื่อเปลี่ยนแมพ**: เพิ่ม `StylizedBloodVfx.ClearAllActive()` เรียกอัตโนมัติเมื่อเปลี่ยนแมพ/เข้า-ออกอาคาร/Retry ([`StylizedBloodVfx.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/VFX/StylizedBloodVfx.cs), [`GameManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs), [`BuildingInteriorManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/World/BuildingInteriorManager.cs))
* **Combat VFX**: แก้ทิศฟันขวาน, เพิ่มลำไฟ Flamethrower 8 เฟรมพร้อมปิดอาการกล้องสั่น, เปลี่ยนการระเบิด ParticleSystem เป็น Pooled 2D VFX
* **Survivor Camp NPCs**: เปลี่ยนชื่อ NPC 12 ตัวและปรับภาพ Portrait การ์ตูนให้คมชัด (รวมถึงแก้ภาพ Mercy `char_street_tactical_umbrella_v1.png` ให้ขอบสมบูรณ์)

---

## 7. สรุปผลตรวจสอบ Multiplayer / Co-op Network Isolation & Win64 Compile

| ระบบ | ขอบเขตการมองเห็นใน Co-op | สถานะตรวจสอบ |
| :--- | :--- | :--- |
| **Night Vision Goggles** | **Local 100%** (เห็นเฉพาะคนใส่ ลูกห้อง/หัวห้องไม่เห็น) | ผ่าน |
| **Thermal Bio-Visor (Red Outliner)** | **Local 100%** (เห็นเฉพาะคนใส่ ลูกห้อง/หัวห้องไม่เห็น) | ผ่าน |
| **`NightVision_HUD` + `HideHudButton`** | **Local UI 100%** + รีเซ็ตครบตอนถอด/Retry | ผ่าน |
| **Tactical Flashlight** | **Co-op Sync เฉพาะแมพเดียวกัน** (เพื่อนเห็นแสงบนพื้นจริง) | ผ่าน |
| **Signal Flare (2 นาที) & UV Flashbang** | **Co-op Sync เฉพาะแมพเดียวกัน** + Host-Authoritative Damage/Stun | ผ่าน |
| **Ruin Environment Dressing & Survivor Camp Clean** | **Deterministic 100%** จาก `stageSeed` และพิกัดแมพ (Host/Client เห็นเหมือนกัน 0 Packet) | ผ่าน |
| **3-Layer Drifting Dust & Wind Debris** | **Local VFX** อิง `DayNightManager` / `WeatherManager` / Biome ที่ซิงก์แล้ว (0 Packet) | ผ่าน |
| **Interior Night Darkness Parity** | **Co-op Sync อัตโนมัติ** อิง `CurrentDarknessAlpha` + สถานะค่ายผู้รอดชีวิต (บ้านร้างมืดเท่าข้างนอก, ค่ายผู้รอดชีวิตสว่างปกติ) | ผ่าน |
| **Multi-Source Night Vision (Campfire & Lamps 50%)** | **Co-op Sync อัตโนมัติ** ใช้ `PlayerRegistry.LocalPlayer` + GPU Array 12 จุดพร้อมกัน (Host/Client เห็นทุกดวงสว่างพร้อมกันไม่กระตุก) | ผ่าน |
| **In-Game `GuideBook` HUD (`[G] GUIDE`)** | **Local UI 100%** ไม่หยุด `Time.timeScale`, บล็อกการยิง/ปุ่มลัดเฉพาะเครื่องที่เปิด, ปิดอัตโนมัติเมื่อเปลี่ยนฉาก/Retry | ผ่าน |
| **Win64 Compile (Editor + Standalone)** | **0 Errors** | ผ่าน |

---

## 8. ยกเครื่อง Performance `Gameplay_3D` สู่ 60 FPS & ขยายรัศมีไฟฉาย `+25%`

* **แก้คอขวด CPU/GC หลัก (`Update 86.65ms -> 0.7ms`)**:
  - เพิ่ม O(1) zero-GC dictionary cache ใน [`ItemDatabase.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/ItemDatabase.cs) และ [`WeaponArtifactManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/WeaponArtifactManager.cs) หยุดการสแกน 338 ไอเทม + `Resources.LoadAll` ทุกเฟรม
  - เพิ่ม dirty-check และลดการอัปเดตซ้ำใน [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`PlayerHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/PlayerHUD.cs), [`TimeHUDController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/TimeHUDController.cs), [`DayNightManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/DayNightManager.cs), [`ShiftSkillHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/ShiftSkillHUD.cs), [`NightCombatItemManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NightCombatItemManager.cs), และ [`PerformanceMonitorRuntime.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Debug/PerformanceMonitorRuntime.cs)
* **ลด DrawCalls & ShadowCasters (`585 -> 170`)**:
  - ปิด `ShadowCastingMode`, `BuildingDoorWarpTrigger`, และ `AutoCollider` บนฉากตึกมุมขอบแผนที่ใน [`EnvironmentManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/EnvironmentManager.cs), เปิด GPU Instancing บนวัสดุถนน, และปิด `requiresColorTexture` / ปรับเงาใน [`AtmosphericLightingController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/AtmosphericLightingController.cs) + [`PC_RPAsset.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Settings/PC_RPAsset.asset)
* **ขยายรัศมีไฟฉายรอบตัว `+25%`**: เพิ่ม `haloScale = lerp(1.0, 1.25, flashlight)` ใน [`NightDarknessOverlay.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/NightDarknessOverlay.shader)

---

## 9. แต่งฉากเมืองร้าง Post-Apocalyptic, World-Space Weathering, แก้โมเดลกระสอบทราย & ค่ายผู้รอดชีวิตสะอาดไร้หมอก

* **แก้โมเดลกระสอบทราย [`Apoc_Prop_Sandbag_Pile.fbx`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedEnvironment/Apoc_Prop_Sandbag_Pile.fbx)**: ปั้นใหม่ใน Blender ให้ตั้งตรงแกน Y-up วางแนบพื้น `Y = 0.00` (กระสอบทราย 3 ชั้นทรงโค้งพร้อมปลายมัด) และอัปเดต Collider ใน [`Apoc_Prop_Sandbag_Pile.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Environment/Apoc_Prop_Sandbag_Pile.prefab)
* **World-Space Weathering & Overgrown Ruin Dressing (3 DrawCalls ภายนอก + 2 DrawCalls ภายใน)**:
  - สร้าง [`RuinEnvironmentDresser.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RuinEnvironmentDresser.cs), [`WeatheredWorldLit.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/WeatheredWorldLit.shader), และ [`RuinClutterShader.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/RuinClutterShader.shader) (ลงทะเบียนใน `GraphicsSettings.asset`)
  - เติมคราบดินโคนตึก รอยฝนไหล คราบสนิม ฝุ่นบนหลังคา เถาวัลย์/หญ้ารก เศษคอนกรีต ถังน้ำมันสนิม ไม้ตอกหน้าต่าง รถเอียงยางแบน คราบน้ำมัน และตกแต่งภายในอาคารร้าง (กระดาษปลิว คราบน้ำ กระเบื้องแตก เศษกระจก เถาวัลย์มุมห้อง) แบบ batched mesh ไม่กิน FPS
* **ค่ายผู้รอดชีวิตสะอาด มีชีวิตชีวา และไร้หมอกตอนกลางคืน**:
  - เมื่ออยู่ในแมพค่ายผู้รอดชีวิตที่มี NPC (`IsCurrentStageInhabitedSurvivorCamp()`) จะคืนวัสดุตึกให้สะอาดไม่เก่าโทรม (`RestoreOriginalMaterialsOnContainer` + `_GlobalSurvivorCampClean`) และปิดหมอกความมืด/หมอกพื้นตอนกลางคืนอัตโนมัติ
* **ตรวจสอบ Addressables**: ตรวจสอบกลุ่ม Addressables ทั้งหมดแล้วไม่มี Reference ขาดหรือพัง (`0` dangling refs)

---

## 10. ระบบฝุ่นและเศษใบไม้/กระดาษปลิวตามลม 3 ชั้น + ความมืดในบ้านร้างตอนกลางคืนเท่าข้างนอก

* **ฝุ่นฟุ้งแบบสุ่มเปิด-ปิดอัตโนมัติ + ปิดฝุ่นทันทีตอนฝนตก/หิมะตก ([`AtmosphericLightingController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/AtmosphericLightingController.cs), [`AtmosphericDustMote.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/AtmosphericDustMote.shader))**:
  - รองรับการเปิด-ปิดฝุ่น (`DustEnabled` / `SetDustEnabled(bool)`) พร้อมระบบสุ่มเปิด-ปิดตามช่วงเวลา (`enableRandomDustCycle`) แบบ Deterministic อิงเวลาที่ซิงก์กับ `DayNightManager` (Host/Client เห็นช่วงฝุ่นเปิด-ปิดตรงกัน)
  - ปิดฝุ่นและเศษใบไม้ทั้งหมดทันทีเมื่อฝนตกหรือหิมะตก (`WeatherManager.IsRaining` / `IsSnowing`) โดยคงระบบฝนและหิมะไว้ตามปกติ และลบเส้น `StylizedRisingWisp` บนพื้นออกเรียบร้อย
* **เปลวไฟกองไฟ 2D VFX 16 เฟรม (4×4 Flipbook) ([`CampfireBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/CampfireBuilding.cs), [`VFX_CampfireFlame_16F.png`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/VFX/VFX_CampfireFlame_16F.png))**:
  - เพิ่มแผ่นสไปรต์เปลวไฟการ์ตูน 16 เฟรมวนลูปเนียน (ลงทะเบียนใน Addressables แล้ว) แสดงผลด้วย `Custom/StylizedFlipbookVfx` (`1` DrawCall, 0 เงา, Zero GC) หันรับมุมกล้อง Top-Down อัตโนมัติบนกองไฟทุกจุดทั้งในค่ายผู้รอดชีวิตและกองไฟที่ผู้เล่นคราฟต์ (ซิงก์ Co-op อัตโนมัติ)
* **ระบบดรอปเฉพาะจุด + คู่มือ Guidebook ([`LootContainer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/LootContainer.cs), [`BuildingInteriorManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingInteriorManager.cs), [`guidebook-items-and-loot.md`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Docs/guidebook-items-and-loot.md))**:
  - แยกตารางดรอปตามประเภทภาชนะ (ถังขยะไม่ดรอปยา, รถ/ตู้เหล็กดรอปสายไฟและเหล็ก, กองซากปูนดรอปหิน/ไม้/เซรามิก, ตู้ยาดรอปยา, ตู้เย็นดรอปอาหาร/น้ำ) พร้อมเพิ่มจุดหาของให้วัตถุดิบคราฟต์ 14 ชิ้นและ `Gas Canister` ครบ 100%
* **ความมืดในอาคารร้างตอนกลางคืนเท่าข้างนอก ([`BuildingInteriorManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingInteriorManager.cs))**:
  - แก้ปัญหาเข้าบ้านตอนกลางคืนแล้วสว่างจ้า: อาคารร้างนอกค่ายจะไม่เปิด `InteriorOverrideActive` และปรับ `RenderSettings.ambientLight` + ไฟเพดาน (`_interiorCeilingLights`) ให้หรี่มืดตาม `DayNightManager.CurrentDarknessAlpha` แบบเรียลไทม์ ทำให้ต้องใช้ไฟฉาย / NVG / Thermal / โคมไฟเหมือนอยู่ข้างนอกเป๊ะ
  - อาคารภายในค่ายผู้รอดชีวิตที่มีคนอาศัย (`IsCurrentStageInhabitedSurvivorCamp()`) ยังคงสว่างอบอุ่นทั้งกลางวันและกลางคืนตามปกติ

---

## 11. โมเดลกองไฟ Low-Poly ใหม่ + Multi-Source Vision (กองไฟ + โคมไฟ/ตะเกียง 50%) + Hoodie Boy Portrait

* **โมเดลกองไฟ Low-Poly ใหม่ & วัสดุ URP แยกชิ้น ([`Apoc_Prop_Campfire.fbx`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedEnvironment/Apoc_Prop_Campfire.fbx), [`MAT_CampfireFlame_16F.mat`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/VFX/MAT_CampfireFlame_16F.mat))**:
  - ปั้นโมเดลกองไฟวงหิน 10 ก้อนสีเทาเย็น + ท่อนไม้ไขว้ 5 ท่อน + ถ่านเรืองแสงใน Blender และแยก Material URP Lit 7 ไฟล์ใน `Assets/GeneratedEnvironment/CampfireMats/` หมดปัญหาสีชมพูบานเย็น พร้อมติดลูก `CampfireFlame2D_16F` ล่วงหน้าลงบน Prefab กองไฟทั้ง 4 ตัว
  - ยก `fireLight` ขึ้นสูง `Y = +0.95m` (`intensity = 7.5–10.5`, `range = 20m`) และปรับตำแหน่ง/ขนาดเปลวไฟให้อยู่กลางกองไม้พอดี
* **Multi-Source Night Vision GPU Array (สูงสุด 12 แหล่งแสงพร้อมกัน) ([`NightDarknessOverlay.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/NightDarknessOverlay.shader), [`NightDarknessController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/NightDarknessController.cs))**:
  - อัปเกรด Shader จากกองไฟเดี่ยวเป็น Array `_GlobalCampfirePositions[12]` เพื่อเปิดวงสว่างทุกกองไฟและโคมไฟพร้อมกันแบบกลมกลืน ไม่เปิด-ปิดกระตุกตอนเดินผ่านระหว่าง 2 ดวง และยึดขอบเขตวงสว่างตามตำแหน่งของกองไฟ/โคมไฟจริง (4 มุมจอนอกระยะยังคงมืด)
  - เพิ่มวงสว่างตอนกลางคืน **ขนาด 50% ของกองไฟ (`lightHoleRadius = 0.31` เทียบกับกองไฟ `0.62`)** ให้กับเสาตะเกียง [`WoodenLanternPostBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/WoodenLanternPostBuilding.cs), แท่นไฟสติ [`SanityBeaconBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/SanityBeaconBuilding.cs) (เมื่อมีไฟเลี้ยง), และโคมไฟตั้งพื้น/โต๊ะในบ้าน [`ToggleableLampFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/World/ToggleableLampFurniture.cs) (เมื่อกด `[E]` เปิดไฟ) พร้อมแก้ Co-op `PlayerRegistry.LocalPlayer` ครบทุกไฟล์
* **อัปเดตภาพ Portrait NPC `char_hoodie_boy_v1.png`**: วาดใหม่สไตล์การ์ตูนเวกเตอร์ตัดขอบพื้นโปร่งใสสะอาดและอัปเดต Addressables `Images_Group.asset`

---

## 12. หน้าต่างคู่มือเอาตัวรอด `GuideBook` HUD บนหน้า Gameplay (`[G] GUIDE`)

สร้าง [`GuideBookUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/GuideBookUI.cs) และเชื่อมต่อกับ [`HUDNavigationManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/HUDNavigationManager.cs), [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), และ [`GameManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs):

* **ปุ่ม `[G] GUIDE` บน Gameplay HUD (ซ่อนอัตโนมัติใน MainMenu)**:
  - ออกแบบโทน Comic-Bold ขอบทอง-พื้นม่วงเข้มเข้าชุดกับ HUD หลัก วางเรียงถัดจากกลุ่มปุ่ม `[TAB] / [U] / [C] / [ESC]` มุมขวาล่าง เปิด/ปิดได้ทั้งการคลิกปุ่มและปุ่มลัด **`G`** (หรือกด **`ESC`** / คลิกพื้นหลังเพื่อปิดผ่าน `IPopUp` / `PopUpManager`)
* **คู่มือ 6 หมวดพร้อมช่องค้นหาเรียลไทม์ + ไอคอนไอเทมจริงจาก `ItemDatabase`**:
  - ครบทั้ง 6 แท็บ: **`LOOT MAP`** (ตารางดรอปตามภาชนะและอาคาร), **`MATERIALS`** (แหล่งหาวัตถุดิบคราฟต์และร้านค้า), **`WEAPONS`** (อาวุธ + ระบบ Alias กระสุน + Trait อาวุธประชิด), **`SURVIVAL`** (แสงกลางคืน กองไฟ โคมไฟ 50% NVG Thermal อาหาร/น้ำ/สติ), **`MONSTERS`** (วิธีรับมือซอมบี้ บอส เอเลี่ยน หุ่นยนต์), และ **`CONTROLS`** (ปุ่มลัดและทริคเอาตัวรอด)
  - ใช้ตัวอักษร ASCII มาตรฐาน 100% ไร้ปัญหาสี่เหลี่ยมฟอนต์ (`□`)
* **Co-op & Input Safe 100%**:
  - เป็น UI ฝั่ง Local เท่านั้น ไม่หยุด `Time.timeScale` เพื่อความลื่นไหลใน Online Co-op
  - บล็อกการยิง/ฟัน/เลื่อนลูกกลิ้งอาวุธ/ปุ่มลัดขณะเปิดหรือพิมพ์ในช่อง Search (`HUDNavigationManager.IsTypingInInputField()`) สลับหน้าต่างกับ `Inventory / Craft / Upgrade / Setting` โดยไม่ซ้อนทับ และปิดอัตโนมัติเมื่อเปลี่ยนซีนหรือ Retry (`GameManager.ResetAllGameplayStateForRetry()`)
