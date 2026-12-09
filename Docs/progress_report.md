# บันทึกความคืบหน้าการพัฒนาโครงการ (The Last Empire / Junk Cyclone Crisis)

**วันที่บันทึกล่าสุด**: 10 ธันวาคม 2026  
**สถานะ Git**: `main` (Synced ล่าสุด: อัปเกรดโมเดลบ้าน/ตึก/แลนด์มาร์ก/พร็อพ/รถ/เฟอร์นิเจอร์เป็นขอบมนเนียน + Weighted Normals, เปลี่ยน Item Drop เป็นลูกบาศก์มน Superellipsoid (`432 tris`), แก้ Material ชมพู `Building_StorageCrate.prefab`, แก้บั๊ก Shader `WeatheredWorldLit` + สุ่มรถมอม 30% / ปกติ 70% แบบ Deterministic ซิงค์ Co-op 100%, และ Optimize Shader ALU & Polygon รวมลด ~45–64%)  

---

## 38. ยกเครื่องโมเดลขอบมน (Bevel + Weighted Normals) + Item Drop ทรงลูกบาศก์มน + แก้ Shader `WeatheredWorldLit` & สุ่มรถมอม 30% ซิงค์ Co-op + Optimize GPU/Poly/GC
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - โมเดลบ้าน ตึก แลนด์มาร์ก พร็อพ รถ & เฟอร์นิเจอร์ขอบมน (Export ทับที่เดิมคงชื่อ Mesh/Material ไม่หลุด Prefab):
    - [`Create_Stylized_US_Houses.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Stylized_US_Houses.py), [`Create_Stylized_US_Midrises.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Stylized_US_Midrises.py), [`Create_Stylized_US_Landmarks.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Stylized_US_Landmarks.py), [`Create_Stylized_US_Props.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Stylized_US_Props.py), [`Create_Stylized_US_Vehicles.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Stylized_US_Vehicles.py), [`Create_Apocalypse_Environment.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Apocalypse_Environment.py), [`Create_LowPoly_Furniture_30.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_LowPoly_Furniture_30.py)
  - Item Drop ทรงลูกบาศก์มนกลม & แก้กล่องเก็บของสีชมพู:
    - [`Create_ItemDrop_RoundedCube.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_ItemDrop_RoundedCube.py) → [`ItemDrop_RoundedCube.obj`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedModels/ItemDrop_RoundedCube.obj), [`ItemPrefabs.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Item/ItemPrefabs.prefab), [`Building_StorageCrate.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Building/Building_StorageCrate.prefab)
  - Shader ความเก่า/สนิม/รอยถลอก & ระบบสุ่มรถมอม 30% ซิงค์ Co-op + Optimize:
    - [`WeatheredWorldLit.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/WeatheredWorldLit.shader), [`RuinEnvironmentDresser.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RuinEnvironmentDresser.cs)
  - สรุปรายละเอียดประจำวัน: [`work-summary-2026-12-10.md`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Docs/work-summary-2026-12-10.md)
- **รายละเอียดการพัฒนา**:
  1. **อัปเกรดขอบมนทุกชุดโมเดล (Bevel + Smooth Shading + Weighted Normals)**:
     - ปรับ Generator บ้าน (14), ตึก (7), แลนด์มาร์ก (17), พร็อพ & อนุสาวรีย์ (15), ชุด Apocalypse (28), รถ & มอเตอร์ไซค์ (13), และเฟอร์นิเจอร์ (30) ให้ใช้ Bevel แบบสัดส่วนพร้อม `WEIGHTED_NORMAL` และคงชื่อ Mesh/Material เดิมครบทุกตัวเพื่อให้ Prefab ใน Unity อัปเดตอัตโนมัติ (ตรวจสอบแกน Y-up และ Material slot ครบทุกชุด พร้อมคืน `Assets/GeneratedBaseItems/` ที่สคริปต์เก่าเป็น Z-up กลับให้ตรงสมบูรณ์)
     - เพิ่มดีเทลรถเก่าพังบนโมเดล 3D (กันชน/แร็คเอียงเล็กน้อย, ฝากระโปรงแง้ม, รอยร้าวกระจกหน้า, ไฟหน้าซ้ายแตก, กระจกมองข้างหาย 1 ข้าง) โดยไม่เพิ่ม Material slot ใหม่
  2. **Item Drop ทรงลูกบาศก์มนกลม & แก้ `Building_StorageCrate.prefab` สีชมพู**:
     - สร้าง [`ItemDrop_RoundedCube.obj`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedModels/ItemDrop_RoundedCube.obj) ทรง Superellipsoid (`p = 3.8`, ขนาด `1×1×1`, Smooth Analytic Normals, UV 6 ด้านตั้งตรงไม่กลับด้าน) ผูกเข้า [`ItemPrefabs.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Item/ItemPrefabs.prefab) ด้วย GUID คงที่ — ซิงค์ทั้ง Host & Client ผ่าน `NetworkLootManager`
     - แก้ [`Building_StorageCrate.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Building/Building_StorageCrate.prefab) ที่เดิมเป็น Cube เปล่า Material ว่าง (`{fileID: 0}`) ไปใช้ลังไม้ `11_Wooden_Storage_Crate.fbx` พร้อม Material ครบ 10 ช่อง
  3. **แก้บั๊ก Shader `WeatheredWorldLit` + สุ่มรถมอม 30% / ปกติ 70% (Co-op Synced 100%)**:
     - ลบอักษรไทย `ทร` ที่ติดอยู่บรรทัดแรกของ [`WeatheredWorldLit.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/WeatheredWorldLit.shader) (ต้นเหตุที่ทำให้ระบบสนิม/โคลน/ฝุ่นไม่ทำงานทั้งเกม) และเพิ่มเลเยอร์ `_DamageStrength` (คราบเขม่า, สีถลอก, รอยขูดขีด)
     - เพิ่ม `IsDeterministicWornVehicle(stageSeed, worldPos)` และ `WeatheringProfile.VehicleClean` ใน [`RuinEnvironmentDresser.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RuinEnvironmentDresser.cs) สุ่มรถมอม **30%** และรถสะอาดปกติ **70%** (รถปกติยังรับฝนเปียก/หิมะได้) โดยคำนวณจาก `stage.stageSeed` + พิกัดจอด (0 Network packets, ตรงกัน 100% ระหว่าง Host & Client และเรียก `RestoreOriginalMaterialsOnContainer` ก่อนทุกด่านเพื่อรองรับรถที่ถูก Pool ข้ามด่าน)
  4. **Performance Optimization (GPU Shader + Polygon + GC)**:
     - เปลี่ยน `WeatherHash` เป็น ALU ล้วนไร้ `sin()` + ลด Noise taps จาก **15 → 4 taps/pixel** (ลดโหลด Fragment Shader ~8 เท่า)
     - ลด Polygon ของตึก/บ้าน/รถ/Item Drop ลง **44–64%** (`Stylized_Apoc_Building_01`: `20,376 → 8,936 tris`, `Suburban_B`: `12,344 → 5,048 tris`, `Police_SUV`: `9,352 → 5,208 tris`, `ItemDrop_RoundedCube`: `1,200 → 432 tris`) และใช้ `List<Renderer>` กลางลด GC Alloc ตอนเปลี่ยนด่าน

---

## 37. ระบบ Interactive Tutorial + `NotificationHUD` + แก้ Co-op ซิงค์ปัด/สะท้อนกระสุน & กระสุนหุ่นยนต์ + แก้ NPC เริ่มต้นซ้อน 2 ตัวตอน Rejoin + ซ่อนชื่อ/เลือดศัตรูนอกระยะมองเห็นตอนกลางคืน
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - ระบบซิงค์ Co-op ปัด/สะท้อนกระสุน & กระสุนหุ่นยนต์ (`RobotAI`):
    - [`Projectile.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Combat/Projectile.cs), [`PlayerController.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`ShiftAbilities.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Character/ShiftAbilities.cs)
    - [`NetworkPlayerBridge.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkPlayerBridge.cs), [`EmpireNetworkManager.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/EmpireNetworkManager.cs), [`RobotAI.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Combat/RobotAI.cs), [`NetworkEnemyBridge.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkEnemyBridge.cs)
  - แก้บั๊ก Rejoin Co-op เห็น NPC เริ่มต้นซ้อน 2 ตัว:
    - [`GameManager.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs)
  - ซ่อนชื่อ/เลือดศัตรูนอกระยะมองเห็นตอนกลางคืน (คงโมเดลศัตรูไว้เหมือนเดิม):
    - [`NightDarknessController.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Rendering/NightDarknessController.cs), [`BaseEnemyAI.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Combat/BaseEnemyAI.cs), [`EnemyHealthText.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Combat/EnemyHealthText.cs)
  - ระบบ Interactive Tutorial, `NotificationHUD`, `QuickSlot_HUD` & UI Fixes (3 ธ.ค. 2026):
    - [`planned-tutorial-system.md`](file:///d:/TLEGIT/TheLastEmpire/Docs/planned-tutorial-system.md), `TutorialManager.cs`, `TutorialHUD.cs`, `NotificationHUD.cs`, `Assets/Resources/Tutorial/tutorial_steps.json`
- **รายละเอียดการพัฒนา**:
  1. **แก้ Co-op ซิงค์ปัด/สะท้อนกระสุนทุกช่องทาง & ซิงค์กระสุนหุ่นยนต์ (`RobotAI`)**:
     - ขยาย Latency Corridor ใน `PlayerController.SwatEnemyProjectileFromNetwork` (`along -4.5m .. +14.0m`, รัศมี `11.5m`) รองรับทั้งขา Host→Client และ Client→Host และ **แสดงประกายไฟ + `"PARRY!"` ที่จุดปัดเสมอ** แม้กระสุนบนเครื่องเพื่อนจะชนตัวละคร Remote หรือกำแพงหายไปก่อนแพ็กเก็ตมาถึง (พร้อมระบบ Dedup `0.35s` กันเด้งซ้ำและเคลียร์ใน `GameManager.ResetAllGameplayStateForRetry()`)
     - แก้ `Projectile.Deflect(...)` ให้รีเซ็ต `_isEnemyProjectile = false`, ใช้ `_activeSpeed`, รองรับ `isRemoteVisual: true` (ป้องกันดาเมจเบิ้ลกับ `EnemyDamageRequest` ใน Co-op) และแสดง VFX + `"PARRY!"`
     - ขยายแพ็กเก็ต `NetPacketType.ProjectileParrySync` ให้ส่ง `parryMode` (`0 = MeleeDismiss`, `1 = DeflectBounce`) และ `deflectDir`, เชื่อมซิงค์การสะท้อนกระสุนของ Rebel (`CycloneSwing`) และเพิ่มการสะท้อนกระสุนพร้อมซิงค์ให้ Juggernaut (`UnstoppableCharge`) ด้วย `QueryTriggerInteraction.Collide`
     - เพิ่ม `NetworkEnemyBridge.TelegraphRobotBullet = 11` และ `RobotAI.SpawnSyncedRobotBullet(...)` ซิงค์กระสุนชุด 5 นัดของหุ่นยนต์จาก Host ไปให้ Client เห็นและปัดได้ตรงกันทุกเครื่อง
  2. **แก้บั๊ก Client ออกห้องแล้วเข้าใหม่ (Rejoin) เห็น NPC เริ่มต้นซ้อน 2 ตัว (`GameManager.cs`)**:
     - เพิ่ม `_lastInitializedSceneHandle` ป้องกัน `GameManager.OnSceneLoaded` ล้าง `_activeNPCs` ทิ้งโดยไม่ทำลายตัวเก่าแล้วเสกซ้ำรอบ 2 หลังจาก `EmpireNetworkManager.OnSceneLoaded` → `NetworkStageSyncManager` เพิ่งสร้างด่านให้ซีนเดียวกันเสร็จ
     - เพิ่ม `ClearActiveNPCsInScene(destroyLiveObjects: true)` กวาดทำลาย NPC ค้างในซีนก่อนเปลี่ยนด่าน และข้ามการรัน `OnSceneLoaded` ในซีนที่ไม่ใช่เกมเพลย์ (`MainMenu`)
  3. **ซ่อนชื่อและเลือดศัตรูนอกระยะมองเห็นตอนกลางคืน (`NightDarknessController.cs` + `BaseEnemyAI.cs` + `EnemyHealthText.cs`)**:
     - เพิ่ม `NightDarknessController.IsWorldPositionVisibleAtNight(Vector3 worldPos)` คำนวณตรงกับ `NightDarknessOverlay.shader` (รองรับกลางวัน/ในบ้าน, รัศมีไฟฉายรอบตัว, กรวย Tactical Flashlight, แสงกองไฟ `CampfireBuilding`, และไอเทมกลางคืนทั้งฉาก NVG / Signal Flare / Thermal Bio-Visor / UV Flashbang) พร้อมยึด `PlayerRegistry.LocalPlayer` เสมอใน Co-op
     - ซ่อนเฉพาะ `nameText`, `healthText`, `healthSlider`, และ `EnemyHealthText` เมื่อศัตรูอยู่นอกระยะมองเห็นตอนกลางคืน โดยยังแสดงตัวโมเดลศัตรูตามปกติ (ทำงานครบทั้งบน Host และ Co-op Puppet ฝั่ง Client)
  4. **ระบบ Interactive Tutorial, `NotificationHUD`, `QuickSlot_HUD` & UI Fixes (3 ธ.ค. 2026)**:
     - เพิ่มระบบ Tutorial 4 เฟส 13 ขั้นตอนพร้อมด่าน Tutorial 3×3 JSON, แจ้งเตือนเข้าเกมครั้งแรกผ่าน `NotificationHUD`, อัปเดต `QuickSlot_HUD`, และแก้บั๊กเมาส์หาย / MainMenu Visuals
     - ผ่านการตรวจสอบ Network (Host + Client Co-op) และ Compile Check ทั้ง **Win64 (`0 errors`)** และ **WebGL (`0 errors`)**

---

## 36. แคมป์ผู้รอดชีวิต 3×3 เต็มรูปแบบ (25 NPCDataSO + ตึก/บ้านเข้าได้ + ฉากรอบเมือง) + อาวุธ Artifact ล็อกเป้าตามกระสุน & หักกระสุนตามยิงเบิ้ล/แฉก + NPC E-to-Hub ไม่หยุดเวลา & แก้บั๊ก Build + Category Badge + ปรับโมเดล Chibi
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - ระบบ Artifact Combat (Sky Homing Multi-Lock & Multishot/Burst Ammo Consumption):
    - [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`NetworkPlayerBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkPlayerBridge.cs)
  - ระบบ NPC E-to-Hub (`[E]` เปิด Hub → `[E] SHOP` / `[Q] TALK`), แก้ชื่อ/รูปทับ, ไม่หยุดเวลา & แก้บั๊ก Procedural UI ใน Build:
    - [`DialogueUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/DialogueUI.cs), [`DialogueDatabase.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/DialogueDatabase.asset), [`DialogueDatabaseInitializer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/DialogueDatabaseInitializer.cs), [`ShopUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/ShopUI.cs), [`GameManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs)
  - แคมป์ผู้รอดชีวิต 3×3 (`SurvivorCamp_Haven`), 25 `NPCDataSO`, Addressables, ตัวนั่งม้านั่ง & ฉากขอบเมือง:
    - `Assets/Resources/Stages/SpecialEvent/SurvivorCamp_Haven_C/N/S/E/W/NE/NW/SE/SW.json` (ครบทั้ง 9 ช่อง = `347 obstacles` + `357 decorations`)
    - `Assets/Resources_Addressable/Database/NPCData/NPC_Camp_*.asset` (สร้างเพิ่ม 20 ตัว รวมเป็น `25/25` ตัวใน [`NPCDatabase.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/NPCDatabase.asset) + [`Default Local Group.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/AddressableAssetsData/AssetGroups/Default%20Local%20Group.asset))
    - [`NPCController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NPCController.cs), [`NPCDatabase.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/NPCDatabase.cs), [`NPCDatabaseInitializer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/NPCDatabaseInitializer.cs), [`StageTemplateData.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/StageTemplateData.cs), [`EnvironmentManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/EnvironmentManager.cs)
  - UI Category Badge, Minimap, `[F1]` Quick-Warp แคมป์ & ปรับโมเดล Chibi:
    - [`InventoryItemSlot.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/InventoryItemSlot.cs), [`LootUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/LootUI.cs), [`WaterPurifierHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/WaterPurifierHUD.cs)
    - [`MinimapUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/MinimapUI.cs), [`BossSpawnerRuntime.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BossSpawnerRuntime.cs)
- **รายละเอียดการพัฒนา**:
  1. **Artifact Multishot / Burst Ammo Consumption & Sky Homing Multi-Lock (`PlayerController.cs`)**:
     - อัปเกรดสกิลคลิกขวา `Rocket_JavelinHoming` (`Barrage Launcher`) ให้ล็อกเป้าและยิงชุดมิสไซล์ตามจำนวนกระสุนที่ยิงออกจริง (`baseShots + mods.bonusPellets`, เช่น `SHOTS X5` → ล็อก 5 เป้า ยิง 5 ลูกไล่ระดับ `0.085 วิ`), หากศัตรูน้อยกว่าจำนวนกระสุนจะล็อกซ้ำแบบ Round-Robin พร้อมวงเป้าล็อกซ้อนกันและเส้นโค้งบานออกบนฟ้า รวมถึงซิงค์ Co-op ครบทุกลูก (`comboStep == 106` + พัดเส้นโค้งฝั่งเพื่อน)
     - ปรับระบบหักกระสุนใน `ShootWeapon` ให้หักตามจำนวนนัดที่ Artifact ยิงออกจริงทั้ง **ยิงเบิ้ล (`bonusBurstShots`)** และ **แยกแฉก (`bonusPellets`)** (เช่น ยิงเบิ้ล 2 ที × 2 แฉก = ใช้ 4 นัด, Shotgun คิดตามจำนวนปลอก), กันกระสุนติดลบ/ยิงลูกผีเมื่อแม็กเหลือไม่ครบชุด และซิงค์จำนวน `pellets` ที่ยิงออกจริงผ่าน `NotifyNetworkShoot`
  2. **แคมป์ผู้รอดชีวิต 3×3 (`SurvivorCamp_Haven`) เต็มรูปแบบ + 25 `NPCDataSO` + ปลดล็อกตึก/บ้านเข้าได้ + ฉากขอบเมือง**:
     - สร้าง `NPCDataSO` ให้ NPC แคมป์ครบทั้ง 20 ตัวใหม่ (รวม 5 ตัวเดิมเป็น `25/25` ตัว) ลงทะเบียนครบใน `NPCDatabase.asset` และ Addressables พร้อม Auto-Sync ใน `NPCDatabaseInitializer`, แก้บั๊ก `Zack` ที่ฝังบน `NPCPrefabs.prefab` รั่วทับตัวอื่น, แก้ `ModelRoot` หมุน 180° ที่ทำให้ NPC หันหลังเวลาเดินเข้าใกล้, จัดโมเดลลานกลาง 10/10 ตัวไม่ซ้ำกัน, และเพิ่ม **`Scout Liam` (`camp_sitter_liam`, `startSitting: true`)** นั่งม้านั่งข้างกองไฟ
     - วางตึกเข้าได้ 2 ตึก (`Building_CornerShop`, `Building_Townhouse`) + บ้านเข้าได้ 2 หลัง (`Building_CottageHouse`, `Building_AlpineChalet`) ในลานกลาง พร้อมปลดล็อกประตูตึก/บ้านทุกหลังในด่าน `SurvivorCamp` (ปลอดภัยไร้ซอมบี้ซุ่มโจมตี)
     - แต่งรายละเอียดครบทั้ง 9 ช่องของแคมป์ (`347 obstacles` + `357 decorations`: เต็นท์, ซุ้มตลาด, กองไฟ, ถุงนอน, ป้อมปืน Sentry Turret, เครื่องปั่นไฟ, รถจอด, หอเก็บน้ำ, โรงอาหาร Diner, บ้านพัก, ต้นไม้/พุ่มไม้) และเพิ่ม `PopulateSurvivorCampBackgroundPools` ให้ฉากขอบนอก (`BackgroundScenery`) มีบ้าน/เต็นท์/หอคอย/ต้นไม้ต่อเนื่องสุดสายตา (Deterministic ตรงกันทั้ง Host & Client)
  3. **ระบบ NPC E-to-Hub (`Dialog_HUD`), ไม่หยุดเวลาตอนคุย & แก้บั๊กกล่องเหลือง Procedural UI ใน Build**:
     - เปลี่ยนการคุย NPC เป็นกด `[E]` เปิด Hub (`[E] SHOP` / `[Q] TALK`), ล้างค่า `speakerName: Pepper` และรูปค้างใน `DialogueDatabase.asset` ให้แสดงชื่อ/รูป NPC จริง, เอา `Time.timeScale = 0` ออกทั้งโหมดเล่นคนเดียวและ Co-op
     - แก้บั๊กเฉพาะใน Build / เข้าเกมจาก `MainMenu` ที่ `GameManager.ResetAllRunStateForNewMatch()` ไปเรียก `DialogueUI.Instance` จนสร้างกล่องเหลือง `DialogueUIManager` พร้อม `DontDestroyOnLoad` มาลบ `Dialog_HUD` ของจริงทิ้ง โดยเพิ่ม `DialogueUI.HasInstance` และให้ `Dialog_HUD` ในซีนแทนที่ตัว Procedural อัตโนมัติ
  4. **Category Badge Icons (`InventoryItemSlot.cs`), Minimap, `[F1]` Quick-Warp แคมป์ & โมเดล Chibi**:
     - เพิ่มช่อง Ref ลาก Sprite Badge ประเภทไอเทม (`Weapon`, `Artifact`, `Consumable`, `Material`, `Ammo`, `Money`, `ETC` + Overrides ย่อย) บน `InventoryItemSlot` พร้อมซ่อนอัตโนมัติบนแถวว่างและส่ง `explicitItemType` จาก `ShopUI`/`LootUI`/`WaterPurifierHUD`
     - ซ่อนจุดม่วงบอสเอเลี่ยนพเนจรบน `MinimapUI`, เพิ่มแถบปุ่ม `[F1]` วาร์ปด่วนไปแคมป์ผู้รอดชีวิต (`Warp to Survivor Camp` + `C1/C2/C3`, Host-Authoritative Co-op Safe), แยกแอนิเมชันฟัน UpperBody/LowerBody (ปิด Knockback อาวุธมีคม), และปรับโมเดล Chibi ไร้จมูก/ผมบ็อบ Elena & Maya/หน้าอกหญิง 6 ตัวละคร
     - ผ่านการตรวจสอบ Network (Host + Client Co-op) และ Compile Check ทั้ง **Win64 (`0 errors`)** และ **WebGL (`0 errors`)**

---

## 35. ระบบ Hitbox Sprite ใหม่ (โปร่งแสง 25%) + ชื่ออาวุธบนสูตรคราฟต์ Artifact + แก้ Addressables `CS0433` Steamworks + 5 ไอเทมต่อสู้กลางคืน + ฟอนต์ TMP 4 ชุด + บอสเอเลี่ยนพเนจร 50k HP + Steam Relay & รีแบรนด์ *Junk Cyclone Crisis*
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - ระบบ Hitbox Sprite ใหม่ (`UI_Hitbox_Sprites.png`, Alpha `0.25`, ไม่หมุน, ไม่ย้อมสี):
    - [`HitboxSpriteLibrary.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/HitboxSpriteLibrary.cs), [`UI_Hitbox_Sprites.png`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/UI/UI_Hitbox_Sprites.png), [`Images_Group.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/AddressableAssetsData/AssetGroups/Images_Group.asset)
    - [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`ShiftAbilities.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Character/ShiftAbilities.cs), [`ZombieAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/ZombieAI.cs), [`RobotAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/RobotAI.cs)
    - [`PlayerPrefabs.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Character/PlayerPrefabs.prefab), [`ZombieLeader.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Character/ZombieLeader.prefab), [`ZombieTank.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Character/ZombieTank.prefab)
  - ชื่อสูตรคราฟต์ Artifact แสดงชื่ออาวุธต่อท้าย:
    - [`CraftingDatabase.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/CraftingDatabase.cs)
  - Steamworks Steam Relay, รีแบรนด์ *Junk Cyclone Crisis* & แก้ Addressables `CS0433` (Win64/WebGL):
    - [`SteamP2PTransport.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Transport/SteamP2PTransport.cs), [`EmpireNetworkManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/EmpireNetworkManager.cs), [`LobbyRelayService.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/LobbyRelayService.cs), [`MultiplayerLobbyUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/UI/MultiplayerLobbyUI.cs), [`SteamBuildPostprocessor.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/SteamBuildPostprocessor.cs)
    - `Assets/Plugins/Facepunch.Steamworks/` (ปลั๊กอิน + แยก Platform `.meta` ครบ 6 ไฟล์), [`MainMenuManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/MainMenuManager.cs), [`ProjectSettings.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/ProjectSettings/ProjectSettings.asset)
  - 5 ไอเทมต่อสู้กลางคืน (Active Night Combat Items) & ฟอนต์ TMP SDF 4 ชุดใหม่:
    - [`NightCombatItemManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NightCombatItemManager.cs), [`NightDarknessOverlay.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/NightDarknessOverlay.shader), [`NightDarknessController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/NightDarknessController.cs)
    - `ITEM0098_TacticalFlashlight` – `ITEM0102_UVFlashbang.asset`, [`NightCombatItems_Sheet.png`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/UI/NightCombatItems_Sheet.png)
    - [`TMProFontAssetAutoCreator.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/TMProFontAssetAutoCreator.cs) + ฟอนต์ SDF `Bungee-Regular`, `ChangaOne-Regular`, `ChangaOne-Italic`, `RussoOne-Regular`
  - บอสเอเลี่ยนพเนจร (Roaming Alien World Boss 50,000 HP) & โมเดล 3D Fungal Cyclops:
    - [`RoamingAlienBossManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/RoamingAlienBossManager.cs), [`AlienBossVisualController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/AlienBossVisualController.cs), [`Tools/Create_Alien_Leader_Boss.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Alien_Leader_Boss.py) → `Alien_Leader_Rigged.fbx`, [`AlienLeader.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Character/AlienLeader.prefab), [`MinimapUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/MinimapUI.cs), [`SaveData.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Save/SaveData.cs)
- **รายละเอียดการพัฒนา**:
  1. **ระบบ Hitbox Sprite ใหม่ (`UI_Hitbox_Sprites.png` + `HitboxSpriteLibrary.cs`) โปร่งแสง 25% ไม่หมุน-ไม่ย้อมสี (`8c9b75e7` + ล่าสุด)**:
     - แทนที่วง/เส้น Hitbox เดิมทั้งหมดด้วย Sprite Sheet ใหม่ `UI_Hitbox_Sprites.png` (`UI_Hitbox_Sprites_0`–`7`) พร้อมลงทะเบียนใน Addressables (`Images_Group.asset`) และสร้าง `HitboxSpriteLibrary.cs` เป็นศูนย์กลางควบคุม (`DefaultHitboxAlpha = 0.25f`)
     - **Sniper Aiming (`Sniper Rifle` / `Eagle Eye`)** = สีแดง (`UI_Hitbox_Sprites_2` + `UI_Hitbox_Sprites_7` + เลเซอร์แดง), **Grappling Hook (`GrapplingHookAbility`)** = สีเหลืองต้นฉบับ (`UI_Hitbox_Sprites_5` + `UI_Hitbox_Sprites_7` + เส้นเชือกเหลือง)
     - **วงกลม AOE ทั้งหมด + ท่าทุบพื้นบอส** ใช้รูปแรก (`UI_Hitbox_Sprites_0`: Boss Stomp/Leap, CycloneSwing, ToxicTrail, SatchelMine, Grenade AOE, Boomer, Robot Kamikaze) และ **ท่าพุ่งชนบอส + Robot Blade Dash** ใช้รูปสุดท้าย (`UI_Hitbox_Sprites_7` ลูกศร `>>>>`)
     - ปิดการหมุนทั้งหมด (วางระนาบพื้นนิ่ง `Quaternion.Euler(90f, 0f, 0f)`), ไม่ย้อมสีทับรูปเดิม (ยกเว้น Sniper สีแดง) และปรับความทึบเป็น **Alpha `0.25` (25%)** ทั้งในโค้ดและ Prefab
  2. **ชื่อสูตรคราฟต์ Artifact แสดงชื่ออาวุธต่อท้าย (`8c9b75e7`)**:
     - ปรับ `CraftingDatabase.cs` ให้ชื่อสูตรคราฟต์ Artifact แสดงเป็น `"{item.itemName} ({weaponLabel})"` (เช่น `Heavy Hollow Point (Pistol)`) โดยไม่กระทบ `resultItem` / `resultItemName` เพื่อให้คราฟต์และเก็บเข้ากระเป๋าได้ตามปกติ
  3. **แก้ปัญหา Addressables Update พัง (`CS0433` Facepunch.Steamworks Win32 vs Win64) (`bbd62be5`)**:
     - แก้ไฟล์ `.meta` ของปลั๊กอิน Facepunch.Steamworks ทั้ง 6 ไฟล์ให้ `Any: enabled: 0` และล็อกแพลตฟอร์มชัดเจน (Win64 / Win32 / Linux64 / macOS) พร้อมครอบ `#if !UNITY_WEBGL && (UNITY_STANDALONE || UNITY_EDITOR)` ใน `SteamP2PTransport.cs` และ `EmpireNetworkManager.cs` ผ่าน Compile ทั้ง Windows 64-bit และ WebGL (`0 errors`)
  4. **5 ไอเทมต่อสู้กลางคืน (Active Night Combat Items) + 4 ฟอนต์ TMP SDF ใหม่ (`a7df726d`, `e11261e6`)**:
     - เพิ่ม 5 ไอเทมใช้งานกลางคืน (`ITEM0098` `Tactical Flashlight`, `ITEM0099` `Night Vision Goggles`, `ITEM0100` `Signal Flare`, `ITEM0101` `Thermal Bio-Visor`, `ITEM0102` `UV Flashbang`) พร้อมระบบแสดงผลใน `NightCombatItemManager.cs` + `NightDarknessOverlay.shader`, วางขายในร้าน `Zack`, สูตรคราฟต์, ไอคอนโปร่งใส และซิงค์ Co-op
     - เพิ่มฟอนต์ TMP SDF 4 ชุด (`Bungee-Regular`, `ChangaOne-Regular`, `ChangaOne-Italic`, `RussoOne-Regular`) พร้อมอัปเกรด `TMProFontAssetAutoCreator.cs` (แปลงฟอนต์อัตโนมัติ + Pre-bake ASCII + Global Font Switcher) และอัปเดต UI/Scenes/Prefabs
  5. **Roaming Alien World Boss (`50,000` Persistent HP) & โมเดล Fungal Cyclops (`72952570`)**:
     - สร้างบอสเอเลี่ยนพเนจร `RoamingAlienBossManager.cs` เลือด 50,000 คงค้างข้ามด่านและบันทึกลงเซฟได้, มีสกิลอาเจียนเรียกลูกน้อง (`Vomit Summon`), วาร์ปย้ายช่องแผนที่ทุก 30 วินาที, แสดงพิกัดบน `MinimapUI`, พร้อมโมเดล 3D Rigged (`Alien_Leader_Rigged.fbx` + `AlienBossVisualController.cs`) และซิงค์ Co-op
  6. **ผสาน Steamworks Steam Relay Co-op & รีแบรนด์ชื่อเกมเป็น *Junk Cyclone Crisis* (`a8bfc764`, `3882dd53`)**:
     - เชื่อมต่อ `Facepunch.Steamworks` (`SteamP2PTransport.cs`, `EmpireNetworkManager.cs`, `LobbyRelayService.cs`, `MultiplayerLobbyUI.cs`) ให้สร้าง/ค้นหา/จอยห้อง Co-op ผ่าน Steam Relay ได้ และปรับชื่อเกมในหน้าเมนู/Lobby/ProjectSettings เป็น **Junk Cyclone Crisis**
  7. **ระบบฤดูกาล 5 วัน & สภาพอากาศครบ 4 แบบ (`WeatherManager.cs`) + ตัวเลขดาเมจฟอนต์ Bungee SDF + แก้ Co-op Sync ครบทุกฟีเจอร์ใหม่**:
     - สร้างระบบฤดูกาลเปลี่ยนทุก **5 วัน** (`Autumn`, `Rainy`, `Winter`, `Summer`) + สภาพอากาศครบ 4 แบบ (**ฝนตกธรรมดา +25% พร้อมบรรยากาศครึ้ม**, **ฝนตกฟ้าผ่าพร้อมสายฟ้า 3D ผ่าลงพื้นจริง**, **หิมะตก**, **พายุหิมะพร้อมไอเย็นขอบจอ**) สุ่มทุก 60 วิ โอกาส 10% ตกนานสุ่ม **1–6 นาที (`60–360 วิ`)**
     - พื้นเปียก & หิมะเกาะพื้น (`WorldSpaceGroundShader.shader`) + หิมะเกาะหลังคาตึก/รถ/ต้นไม้/ของคราฟต์อัตโนมัติ (`WeatherSnowCapOverlay.shader`, ละลายรอบกองไฟ `CampfireBuilding`), ตากฝน/พายุ/พายุหิมะกลางแจ้งลด **สติ/หิว/กระหาย `2x`**, **พายุฝน & พายุหิมะห้ามกด `[Shift]`**, **พายุหิมะลดเลือด `-3 HP/วิ` & เดินช้า `-18%`** (หลบในบ้านหรือยืนใกล้กองไฟกันได้), ซ่อนและป้องกันครบ 100% เมื่อเข้าในบ้าน (`BuildingInteriorManager`), ซิงค์ Multiplayer (`WeatherSync` / `LightningStrikeSync` + ปุ่มครบในเมนู `[F1]` แท็บ `Weather / Events`)
     - อัปเกรด `FloatingDamageNumber.cs` จาก `TextMesh` เก่า (`Arial`) เป็น 3D `TMPro.TextMeshPro` ใช้ฟอนต์ `Bungee-Regular SDF` ตาม `TMP_Settings.defaultFontAsset` ขนาดเท่ากันทุกแบบ (`1.8f`), ดาเมจปกติสีขาว, `HEADSHOT!` สีส้มแดง พร้อมขอบดำหนาและเงา และปรับ TMP Auto Size (`Min 18 / Max 24`) ครบทั้ง 22 Enemy Prefabs
     - แก้ Co-op Sync ครบจุด: กัน Echo สะท้อนกลับของ Signal Flare/UV Flashbang + แคช Flare สำหรับคนเข้าด่านทีหลัง, แก้ UV Flashbang ดาเมจเบิ้ล 2 เท่าฝั่ง Client, แก้โบนัส `Thermal Bio-Visor (+20% vs Aliens)` / `Signal Flare (+15% DMG)` ให้คิดจากคนยิงฝั่ง Client จริง, ซิงค์ไฟฉาย 3D เพื่อน, ซิงค์จุดบอสเอเลี่ยนบน Minimap/เวลานับถอยหลัง/VFX (`RoamingBossSync`), ซิงค์วงเตือนบอส/ศัตรู (`EnemyTelegraphSync`), และซิงค์ภาพสกิล Shift ของเพื่อน (`AbilityVisualSync`) — ผ่าน Compile ทั้ง Windows 64-bit และ WebGL (`0 errors`)

---

## 34. ปิดยิงทะลุเริ่มต้นของ Sniper Rifle + นั่งม้านั่ง Prop_Bench + ปิด Legacy CanvasColider หลังกำแพง Interior
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - สมดุล Sniper Rifle (ต้องใส่ Artifact `grantPierce`):
    - [`ITEM0023_SniperRifle.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/ItemData/ITEM0023_SniperRifle.asset), [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs)
  - นั่งม้านั่งสวนสาธารณะ (`Prop_Bench`) & ปิด Interactive บนพร็อพฉากหลัง:
    - [`Prop_Bench.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Environment/Building/Prop_Bench.prefab), [`FurnitureChairInteractable.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureChairInteractable.cs), [`EnvironmentManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/EnvironmentManager.cs)
  - ปิด Legacy UI Portal (`CanvasColider`):
    - [`Gameplay_3D.unity`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scenes/Gameplay_3D.unity), [`TransitionPortal.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/TransitionPortal.cs)
- **รายละเอียดการพัฒนา**:
  1. **ปิดยิงทะลุเริ่มต้นของ `Sniper Rifle` (`9cce300`)**:
     - เปลี่ยน `canPierce: 1` → `0` ใน `ITEM0023_SniperRifle.asset` (พร้อมปรับคำอธิบาย) และเปลี่ยน `canPierce = false` ใน `PlayerController.cs` เพื่อให้ `Sniper Rifle` ยิงทะลุได้เฉพาะตอนใส่ Artifact สาย Pierce (`Railgun Piercer`, `Anti-Materiel Round`, `Triple-Line Rail`, `One-Shot Sovereign`) เท่านั้น
  2. **ทำให้นั่งม้านั่ง `Prop_Bench` ได้อย่างถูกต้อง (`9cce300`)**:
     - เพิ่มพารามิเตอร์ `facePositiveZ`, `seatHeightOffset`, และ `seatSlideHalfWidth` ใน `FurnitureChairInteractable.cs` และติดลง `Prop_Bench.prefab` (`Park Bench`, หันหน้าออกด้านหน้าม้านั่ง `+Z` ไม่หันเข้าพนักพิง, นั่งได้ทั้งฝั่งซ้าย/กลาง/ขวา `±0.48m` ให้เพื่อน Co-op นั่งข้างกันได้, ฟื้น Sanity `+2.5/s`)
     - อัปเดต `EnvironmentManager.DisableCollidersOnBackgroundObject()` ให้ปิด `FurnitureChairInteractable` และ `LootContainer` บนพร็อพฉากหลัง (`BackgroundScenery`) อัตโนมัติ
  3. **ซ่อน/ปิด `CanvasColider` (Legacy UI Portal เก่า) ไม่ให้วงกลมเหลืองโผล่หลังกำแพง (`46cefee`)**:
     - ปิด `CanvasColider` (`m_IsActive: 0`) ใน `Gameplay_3D.unity` และเพิ่มโค้ดปิด `CanvasColider` / Legacy UI `TransitionPortal` อัตโนมัติใน `TransitionPortal.Start()` เพื่อไม่ให้วงกลมเหลือง `Knob` โผล่ทะลุพื้นหลังสีดำเวลาเข้า Interior

---

## 33. ไอคอน Artifact 234 ชิ้น + ถนนขอบฟุตบาท & Environment Pool + เฟอร์นิเจอร์หันหน้าตรง/นอนเตียง `+1 HP/s` + NPC Poses & Enemy Outline + Friendly Fire 20% + Backpack 70 ช่อง + รถใหม่ปล้นได้ + ซิงค์ Co-op ครบจุด
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - ไอคอน Weapon Artifact 234 ชิ้น & Addressables:
    - `Assets/Resources_Addressable/Image/UI/ARTIFACT1-30.png` – `ARTIFACT211-234.png` (8 แผ่น พร้อม `.png.meta` `nameFileIdTable` ตรงรหัส `ART001`–`ART234`)
    - `Assets/Resources_Addressable/Database/ItemData/Artifacts/ART001`–`ART234.asset` (ครบ `234/234` ชิ้น) + [`Images_Group.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/AddressableAssetsData/AssetGroups/Images_Group.asset)
  - ถนนยางมะตอยขอบฟุตบาทจมลง & Environment Object Pool:
    - [`EnvironmentManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/EnvironmentManager.cs)
  - เฟอร์นิเจอร์ 30 ชิ้นหันหน้าตรง (`-Z`), Interior JSON, นั่งเก้าอี้ & นอนเตียง `[E]`:
    - [`Tools/Create_LowPoly_Furniture_30.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_LowPoly_Furniture_30.py) → `Assets/GeneratedModels/Furniture/BUILD0024..0053.fbx` (30 โมเดล)
    - `Assets/Resources_Addressable/Database/Interiors/INT_01.json` – `INT_10.json` (ปรับ `rotY` 37 จุดให้ตรงมาตรฐานหัน `-Z`)
    - [`BedrollBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/BedrollBuilding.cs), [`FurnitureChairInteractable.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureChairInteractable.cs), [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`InteractionPromptUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/InteractionPromptUI.cs)
  - NPC Cool Stand Poses & URP Toon Outline (NPC/Enemies/Bosses):
    - [`NPCController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NPCController.cs), [`CharacterToonOutline.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/CharacterToonOutline.cs), [`BaseEnemyAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BaseEnemyAI.cs)
  - Multiplayer Friendly Fire 20%, ร้านค้า Backpack Expansion (`70` ช่อง) & Vehicle Loot:
    - [`EmpireNetworkManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/EmpireNetworkManager.cs), [`NetworkPlayerBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/NetworkPlayerBridge.cs), [`Projectile.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/Projectile.cs)
    - [`ITEM0097_BackpackExpansion.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/ItemData/ITEM0097_BackpackExpansion.asset), [`PlayerInventory.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Inventory/PlayerInventory.cs), [`PlayerConfigSO.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/PlayerConfigSO.cs), [`ShopUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/ShopUI.cs)
    - [`LootContainer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Interaction/LootContainer.cs), [`LootUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/LootUI.cs) + Prefabs `Vehicle_Police_SUV`, `Vehicle_Police_Motorcycle`, `Vehicle_FireTruck`, `Vehicle_Taxi_NYC`
  - ระบบซิงค์ Multiplayer Co-op เฟอร์นิเจอร์, Interior & Sleep/Sit Physics:
    - [`NetworkBuildingSyncManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/NetworkBuildingSyncManager.cs), [`NetworkLootManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/NetworkLootManager.cs), [`PlayerController.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.NetHook.cs)
    - [`BuildingObject.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/BuildingObject.cs), [`BuildingPlacer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/BuildingPlacer.cs), [`BuildingManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/BuildingManager.cs), [`BuildingInteriorManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingInteriorManager.cs)
    - [`ToggleableLampFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/ToggleableLampFurniture.cs), [`AnalogRadioFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/AnalogRadioFurniture.cs), [`CropPlanterFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/CropPlanterFurniture.cs), [`FurnitureUtilityInteractable.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureUtilityInteractable.cs)
- **รายละเอียดการพัฒนา**:
  1. **สไลซ์และผูกไอคอน Weapon Artifact ครบทั้ง `234/234` ชิ้น**:
     - สไลซ์ Sprite Sheet โปร่งใส 8 แผ่น (`ARTIFACT1-30` – `ARTIFACT211-234`) ด้วย Alpha Bounding Box แบบกระชับ (`EMPTY_CELLS=0`) อัปเดต `nameFileIdTable` ตรงรหัส `ART001`–`ART234`, ผูก `icon` ลง `.asset` ครบ 234 ชิ้น และลงทะเบียนใน `Images_Group.asset`
  2. **ถนนยางมะตอยขอบฟุตบาทหินทรายลวงตาจมลง + Environment Object Pool**:
     - อัปเกรดทั้งถนน Procedural และช่อง `Street` ใน Template JSON (`GenerateEnvironmentFromTemplate`) ด้วยผิวถนนยางมะตอย ขอบฟุตบาทหินทราย (`Road_SandstoneCurbTop`/`Rim`/`DropFace`) + เงา Alpha Gradient (`Road_RecessShadowDeep`/`Soft`) สร้างมิติฟุตบาทสูงกว่าพื้นถนน พร้อมเส้นปะเหลือง ทางม้าลาย และฝาท่อ
     - เปลี่ยน `Instantiate` ทั้ง `11/11` จุดใน `EnvironmentManager` (ตึก, พร็อพ, ของตกแต่ง, Template, `BackgroundScenery`) มาใช้ `[EnvironmentObjectPool]` (แยกคีย์ Playable/Background, สูงสุด `48`/คีย์) + `_roadPartPool` สำหรับชิ้นส่วนถนน (สูงสุด `640`) พร้อมรีเซ็ต `BuildingDoorWarpTrigger`, `Health` และ `LootContainer.ReinitializeForStage()` ตอนนำกลับมาใช้ใหม่
  3. **เฟอร์นิเจอร์ 30 ชิ้นหันหน้าตรง (`-Z`) + นั่งเก้าอี้ไม่จม + นอนเตียง `[E]` ฟื้น `+1 HP/s`**:
     - ฝังการหมุน Vertex `180°` รอบแกน Z ลงตรงใน `LowPolyBuilder.build_object` (`Tools/Create_LowPoly_Furniture_30.py`) ส่งออกใหม่ครบ 30 FBX และปรับ `rotY` 37 จุดใน `INT_01`–`INT_10.json` เพื่อให้ `rotY = 0` หันหน้าเข้ากล้อง (`-Z`) เหมือนกันหมดทุกชิ้น
     - อัปเกรด `BedrollBuilding` ให้กด `[E]` ขึ้นไปนอนบนเตียงด้วยแอนิเมชัน `Sleep`, เซฟจุดเกิด, ฟื้นเลือด `+1 HP/s` + Sanity, ซ่อนปุ่ม `[E]` ขณะนอน/นั่ง, ลุกได้ด้วยปุ่มเดิน/โจมตี/แดช และยังคงกด `[Z]` ข้ามคืนได้
     - แก้บั๊กตัวละครจมเตียงและจมเก้าอี้ด้วยการเก็บค่า `_savedStandingY` จริงก่อนนั่ง/นอน แล้วยกระดับความสูงบนเตียง (`+0.64m` สำหรับ `WoodenSingleBed`, `+0.08m` สำหรับ `Bedroll`) และเก้าอี้/โซฟา (`+0.16m`) พร้อมปิดแรงโน้มถ่วงชั่วคราวแล้วคืนค่าเดิมเมื่อลุก
  4. **NPC Cool Stand Poses + แก้บั๊กและขยาย URP Toon Outline ให้ศัตรู/บอส**:
     - ให้ NPC แต่ละคนยืนโพสท่าเท่ๆ ประจำตัว (`Zack`, `Maya`, `Elena`, `Otto`, `Roy` ฯลฯ), สลับเป็นท่า `Talk` และหันหน้าหาผู้เล่น/เพื่อน Co-op ที่เดินเข้ามาใกล้ที่สุด แล้วกลับไปยืนโพสเดิมเมื่อไม่มีคนอยู่ใกล้
     - แก้บั๊กโดมสีดำด้านหลัง NPC ใน `CharacterToonOutline.cs` (ข้าม Renderer ที่ปิดอยู่/โปร่งใส/Primitive) และติด `CharacterToonOutline.AttachOrRefresh` ใน `BaseEnemyAI.cs` ให้ศัตรูและบอสทุกตัวมีเส้นตัดขอบคมชัด
  5. **Friendly Fire 20% + ร้านค้า Backpack Expansion (`70` ช่อง) + Loot รถรุ่นใหม่ 4 คัน**:
     - เพิ่ม `NetPacketType.FriendlyFireDamage = 15` (`20%` ดาเมจ) ผ่าน Host Relay ไปยังเจ้าของเครื่องเหยื่อ (และใช้ตรงกับ Co-op Bot) ครอบคลุมกระสุน, ระเบิด, ตีประชิด และสกิล Legendary คลิกขวา พร้อมป้องกันยิงโดนตัวเอง/ดาเมจซ้ำ/ตีเพื่อนที่ล้มอยู่
     - เพิ่มไอเทมร้านค้า `ITEM0097_BackpackExpansion` (`$1500`, `+7` ช่อง, สูงสุด `70` ช่อง) วางขายในร้าน `Zack`, ซื้อได้แม้กระเป๋าเต็ม และแสดงสถานะ `(+7 Slots | xx/70)` / `MAX (70/70)` ใน `ShopUI`
     - ติด `LootContainer` ให้รถรุ่นใหม่ 4 คัน (`Vehicle_Police_SUV`, `Vehicle_Police_Motorcycle`, `Vehicle_FireTruck`, `Vehicle_Taxi_NYC`) พร้อม `LootContainer.GetDistanceToPoint()` วัดระยะจากขอบคอลไลเดอร์ (`ClosestPoint` XZ) ให้กด `[E]` ปล้นได้รอบคันทั้งหน้ารถ ประตู และท้ายรถ
  6. **ชุดซิงค์ Co-op Multiplayer ครบจุด (`04020f1`)**:
     - เพิ่ม `interiorId` ใน `BuildingObject`, `PlacedBuildingNetData`, `NetworkBuildingSyncManager` และ `NetworkLootManager.ResolveContainerStageCoords` ให้เฟอร์นิเจอร์และตู้เก็บของที่วางในบ้านซิงค์แยกตามบ้าน/ชั้นอย่างถูกต้อง
     - เพิ่ม `NetPacketType.FurnitureStateSync = 55` (พร้อม Late-Join Cache) ซิงค์โคมไฟ, วิทยุ, กระถางปลูกผัก, เฟอร์นิเจอร์ Utility และคำสั่งข้ามคืนบนเตียงให้เพื่อนทุกคนเห็นตรงกัน
     - ซิงค์ `isSleeping` + หันหน้านั่งผ่าน `PlayerStateNetPayload`, สลับ `_rb.isKinematic` / `useGravity` บนตัวละครเพื่อนตอนนั่ง/นอนกัน PhysX ดันตกเตียง และใช้ `SetHealthFromNetwork` แทน `TakeDamage` กันเลขดาเมจเด้งซ้ำตอนยิงเพื่อน (`COMPILE_EXIT:0 ERR_COUNT:0`)

---

## 32. ลงทะเบียน Addressables ครบชุด + โมเดล Low-Poly FBX เฟอร์นิเจอร์ 30 ชิ้น (ธีม Survivor Craft) + ผูกไอคอน 52 ชิ้น + 12 แอนิเมชัน Chibi (Sleep/Talk/10 Poses) + ระบบ Toon Ink Character Outline
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - Low-Poly 30 Furniture FBX & Auto-Bake Thumbnails:
    - [`Tools/Create_LowPoly_Furniture_30.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_LowPoly_Furniture_30.py) → `Assets/GeneratedModels/Furniture/BUILD0024..0053.fbx` (30 โมเดล)
    - [`FurniturePrefabBakeTool.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/FurniturePrefabBakeTool.cs), [`FurnitureVisualBuilder.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureVisualBuilder.cs), [`CropPlanterFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/CropPlanterFurniture.cs)
    - อัปเดต 30 Prefabs ใน `Assets/Resources_Addressable/Prefabs/Furniture/` ให้แสดง Low-Poly FBX 3D จริงพร้อม Thumbnail
  - ไอคอนเฟอร์นิเจอร์ & สิ่งปลูกสร้าง + Addressables:
    - [`FurnitureItems_01-29.png`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/UI/FurnitureItems_01-29.png), [`BUILDING1TO22.png`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/UI/BUILDING1TO22.png), [`Images_Group.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/AddressableAssetsData/AssetGroups/Images_Group.asset)
    - [`CraftingDatabase.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/CraftingDatabase.cs) & `BUILD0001`–`BUILD0052.asset`
  - แอนิเมชัน Chibi 12 ท่าใหม่ (Sleep / Talk / 10 Cool Character Poses):
    - [`Tools/Create_Chibi_Sleep_Talk_Poses.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Chibi_Sleep_Talk_Poses.py) → `Assets/GeneratedModels/Chibi_Sleep_Talk_Poses.fbx`
    - [`ChibiExtraAnimationSetupTool.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/ChibiExtraAnimationSetupTool.cs) → แตก 12 `.anim` (`Chibi_Base_Rig_Sleep`, `Talk`, `Pose_01..10`) ลง `Assets/Resources_Addressable/Image/Animation/` + เพิ่ม State ใน [`Chibi_Player_Controller.controller`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/Animation/Chibi_Player_Controller.controller)
  - ระบบเส้นตัดขอบการ์ตูนตัวละคร (URP Toon Ink Outline):
    - [`CharacterToonOutline.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/CharacterToonOutline.shader), [`CharacterToonOutline.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/CharacterToonOutline.cs), [`CharacterOutlineSetupTool.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/CharacterOutlineSetupTool.cs)
    - ผูกอัตโนมัติใน [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs) & [`NPCController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NPCController.cs)
- **รายละเอียดการพัฒนา**:
  1. **ปั้นโมเดล Low-Poly FBX เฟอร์นิเจอร์ 30 ชิ้นจาก Blender 5.3.0 (ธีม Survivor Craft)**:
     - ปั้นด้วย `bmesh` แบบ Flat-Shaded + Bevel + มุมเหล็กดาม/เหล็กตีดำ + พาเลตสีไม้ซีดาร์หม่นเข้าชุดกับ `01_Wooden_Floor`–`23_Wooden_Lantern_Post` พร้อมแยกชิ้น `CropFoliageRoot`/`CropFruitRoot` ใน FBX กระถางทั้ง 5 ชนิด และอัปเดต `FurniturePrefabBakeTool` (`[InitializeOnLoad]`) ให้ใส่ FBX ลง Prefab ทั้ง 30 ชิ้นอัตโนมัติ
  2. **ตั้งชื่อ Sprite ย่อย & ผูกไอคอนครบทั้ง 52 `BuildingData` + Crafting UI**:
     - ตั้งชื่อย่อย 29 Sprite ใน `FurnitureItems_01-29.png.meta` (`BUILD0024`–`BUILD0052`), ผูกไอคอนลง `BUILD0001`–`BUILD0023` จาก `BUILDING1TO22.png` และ `BUILD0024`–`BUILD0052` จาก `FurnitureItems_01-29.png`, ลงทะเบียนใน `Images_Group.asset`, และแก้ `CraftingDatabase.cs` ให้แท็บ `Utility` ดึงไอคอนจริงจาก `BuildingData.icon` อัตโนมัติ
  3. **สร้าง 12 แอนิเมชัน Chibi ใหม่บนกระดูกกลาง `Chibi_Base_Rig`**:
     - ท่านอน (`Sleep`), ท่ายืนคุย (`Talk`), และท่าโพสเท่ๆ ประจำตัวละคร 10 ท่า (`Pose_01_AssassinKnife` – `Pose_10_BlueOperative`) แตกเป็น `.anim` แบบ Loop และผูก State ลง `Chibi_Player_Controller.controller` อัตโนมัติ
  4. **ระบบเส้นตัดขอบการ์ตูน URP (`CharacterToonOutline`)**:
     - ใช้ Smooth Averaged Normals เขียนตรงเข้า `NORMAL` ของเชลล์แยกต่างหาก ทำให้ `SkinnedMeshRenderer` ขยับตามกระดูกทุกท่าโดยไม่มีเส้นแตก + ชดเชยความหนาตามระยะกล้องให้คมชัดทั้งซูมใกล้และ Top-Down (`COMPILE_EXIT:0 ERR_COUNT:0`)

---

## 31. แก้บั๊กฟิสิกส์นั่งเก้าอี้ & บันไดลอย + เพิ่มสูตรคราฟต์เฟอร์นิเจอร์ 30 ชิ้นลงแท็บ Utility + อัปเกรดโมเดลบันได/หน้าต่าง/เฟอร์นิเจอร์ + ปรับระบบ DoorWarpTrigger เฉพาะ Prefab จริง
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - ฟิสิกส์นั่งเก้าอี้, วาร์ปบันได, และโมเดล 3D:
    - [`FurnitureChairInteractable.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureChairInteractable.cs), [`FurnitureVisualBuilder.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureVisualBuilder.cs)
    - [`BuildingInteriorManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingInteriorManager.cs), [`BuildingStairsPortal.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingStairsPortal.cs), [`InteriorWindowDayNightController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/InteriorWindowDayNightController.cs)
  - สูตรคราฟต์เฟอร์นิเจอร์ 30 ชิ้น & ไอคอน:
    - [`CraftingDatabase.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/CraftingDatabase.cs), 30 ไฟล์ `BUILD0024`–`BUILD0053.asset` ใน `Assets/Resources_Addressable/Database/Buildings/`
  - ระบบประตูเข้าบ้านเฉพาะ `BuildingDoorWarpTrigger` & ปรับตำแหน่ง Prefab:
    - [`BuildingDoorWarpTrigger.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingDoorWarpTrigger.cs), [`EnvironmentManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/EnvironmentManager.cs)
    - ปรับตำแหน่ง/จัดระเบียบ `DoorWarpTrigger` บน Prefab บ้านและตึก 20 หลังใน `Assets/Resources_Addressable/Prefabs/Environment/Building/`
- **รายละเอียดการพัฒนา**:
  1. **แก้บั๊กตัวละครดีดลอยขึ้นฟ้าตอนนั่งเก้าอี้ & ขึ้น-ลงบันได**:
     - `FurnitureChairInteractable`: ปิดชนชั่วคราวด้วย `Physics.IgnoreCollision` ระหว่างผู้เล่นกับเก้าอี้ขณะนั่ง วางตัวแนบพื้น (`y ~ 0.05`) รีเซ็ตความเร็ว `Rigidbody` หันหน้าออกทาง `-transform.forward` และขยับตัวออกด้านหน้าตอนลุกก่อนคืนการชน
     - `BuildingInteriorManager`: เพิ่ม `ResolveClearGroundSpawn` เช็กจุดลงพื้นโล่ง วางผู้เล่นแนบพื้น (`y = 0.05`) อัปเดต `rb.position` ตรงๆ และเว้นระยะกันเฟอร์นิเจอร์ทึบในรัศมี `2.65m` รอบประตูออกและบันไดทุกช่อง
  2. **เพิ่มสูตรคราฟต์เฟอร์นิเจอร์ 30 ชิ้นเข้าแท็บ `Utility` + ผูกไอคอนครบชุด**:
     - เพิ่ม `GetRuntimeFurnitureRecipes()` ใน `CraftingDatabase.cs` (รองรับ Deduplicate) พร้อมผูกไอคอนให้ `BUILD0024`–`BUILD0053.asset` ครบทุกชิ้น ให้มองเห็นและคราฟต์ได้ทันทีในหน้า Crafting แท็บ `Utility`
  3. **อัปเกรดโมเดลบันได, หน้าต่าง 3 บาน & เฟอร์นิเจอร์ 30 ชิ้น**:
     - `BuildingStairsPortal`: แก้ทิศทางขั้นบันไดให้ไต่ขึ้นเข้าช่องกำแพงอย่างถูกต้อง พร้อมเพิ่มเป็น 7 ขั้นไม้มีจมูกบันไดและราวกันตกเสาโปร่ง
     - `InteriorWindowDayNightController`: เปลี่ยนกรอบหน้าต่างจากแผ่นทึบ (ที่เคยบังกระจก) เป็นกรอบ 4 ด้านแบบโปร่ง ให้เห็นสีท้องฟ้ากลางวัน/เย็น/กลางคืนผ่านหน้าต่างชัดเจน
     - `FurnitureVisualBuilder`: หมุนด้านหน้าเฟอร์นิเจอร์ทั้ง 30 ชิ้นหันเข้าหากล้อง (`-Z`) และอัปเกรดรายละเอียดรูปทรง 3D เพิ่มเติมครบทุกชิ้น
  4. **ตัดระบบเดาขนาด/เสกประตูปลอมทิ้ง 100% + ปรับปรุง `BuildingDoorWarpTrigger`**:
     - ลบ `sizeLooksLikeBuilding` และการเสก `BuildingEntrance` อัตโนมัติออกจาก `EnvironmentManager` (แก้ปัญหาน้ำพุ/ร้านร่มมีประตูเข้าโผล่) ให้ปลดล็อกเฉพาะ Prefab ที่มี `BuildingDoorWarpTrigger` แปะอยู่จริงเท่านั้น พร้อมตัวเลือก `unlockAllEnterableBuildings = true` และละเว้นคอลไลเดอร์พื้น/ฟุตบาทแผ่นบาง (`IsWalkableGroundCollider`)
     - ปรับสี Gizmo ตอน Play Mode ให้แยกชัดเจน (**เขียว/ฟ้า = เข้าได้**, **เส้นขอบแดงจาง = ถูกล็อก/ถูกขวาง**), เพิ่ม `Start()` auto-unlock สำหรับบ้านที่วางเองใน Scene และอัปเดตตำแหน่ง `DoorWarpTrigger` บน Prefab บ้าน/ตึกที่ปรับแก้ใหม่ทั้งหมด (`COMPILE_EXIT:0 ERR_COUNT:0`)

---

## 30. ระบบเข้าตึก/เข้าบ้านหลายชั้น (JSON 10 แพทเทิร์น) + DoorWarpTrigger 23 ตึก + เฟอร์นิเจอร์ 30 ชิ้น & พืชกินได้ 5 ชนิด + หน้าต่างแสงกลางวัน-กลางคืน + บันทึกสถานะบ้านลง JSON
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - ระบบเข้าบ้าน, ประตูวาร์ป 1.5u, หลายชั้น (2–4 ชั้น), หน้าต่างแสง & ระบบเซฟ JSON:
    - [`BuildingInteriorManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingInteriorManager.cs), [`BuildingDoorWarpTrigger.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingDoorWarpTrigger.cs), [`BuildingEntrance.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingEntrance.cs), [`BuildingExitPortal.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingExitPortal.cs), [`BuildingStairsPortal.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingStairsPortal.cs)
    - [`InteriorTemplateData.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/InteriorTemplateData.cs), [`InteriorWindowDayNightController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/InteriorWindowDayNightController.cs), [`InteriorPersistenceStore.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/InteriorPersistenceStore.cs)
    - [`BuildingDoorWarpSetupTool.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/BuildingDoorWarpSetupTool.cs) (Unity Menu Tool)
    - JSON แพทเทิร์นภายในบ้าน 10 แบบใน `Assets/Resources/Interiors/` (`INT_01_SuburbanHouse_2F.json` – `INT_10_SurvivorSafehouse_2F.json`)
    - ติดลูก `DoorWarpTrigger` (`BoxCollider` `IsTrigger=true`, ความหนา `Z=1.5`) บน Prefab ตึก/บ้านครบ **23 หลัง** ใน `Assets/Resources_Addressable/Prefabs/Environment/Building/`
  - เฟอร์นิเจอร์ใหม่ 30 ชิ้น (`BUILD0024`–`BUILD0053`) + ไอเทมพืชกินได้ 5 ชนิด (`ITEM0092`–`ITEM0096`):
    - [`FurnitureVisualBuilder.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureVisualBuilder.cs), [`FurnitureChairInteractable.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureChairInteractable.cs), [`AnalogRadioFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/AnalogRadioFurniture.cs), [`ToggleableLampFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/ToggleableLampFurniture.cs), [`CropPlanterFurniture.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/CropPlanterFurniture.cs), [`FurnitureUtilityInteractable.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/Furniture/FurnitureUtilityInteractable.cs)
    - 30 Prefabs ใน `Assets/Resources/Prefabs/Furniture/`, 30 `BuildingData` ใน `Assets/Resources_Addressable/Database/Buildings/`, และ 5 Crop `ItemData` (`Fresh Lime`, `Potato`, `Ripe Tomato`, `Sweet Carrot`, `Strawberry`) ลงทะเบียนใน [`ItemDatabase.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/ItemDatabase.asset)
  - กล้อง, ขอบโลกสีดำ, แสงกลางวัน-กลางคืน & Online Co-op แยกชั้น:
    - [`EnvironmentManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/EnvironmentManager.cs), [`GameManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs), [`DayNightManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/DayNightManager.cs), [`CameraFollow.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/CameraFollow.cs), [`NightDarknessController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/NightDarknessController.cs), [`AtmosphericLightingController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Rendering/AtmosphericLightingController.cs), [`BuildingManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/BuildingManager.cs)
    - [`NetDataModels.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Data/NetDataModels.cs), [`PlayerController.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/PlayerController.NetHook.cs), [`GameManager.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/GameManager.NetHook.cs), [`NetworkPlayerBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkPlayerBridge.cs), [`NetworkEnemyBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkEnemyBridge.cs), [`NetworkLootManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkLootManager.cs), [`EmpireNetworkManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/EmpireNetworkManager.cs)
- **รายละเอียดการพัฒนา**:
  1. **ระบบเข้าตึก/เข้าบ้านหลายชั้น (2–4 ชั้น) บน `CGround` แมพกลางเดิม + ล็อกขอบโลกสีดำสนิท**:
     - สุ่มปลดล็อก 1–2 หลังต่อด่านแบบ Deterministic จาก `stageSeed` ใช้ `DoorWarpTrigger` (`IsTrigger=true`, ความหนา `1.5` หน่วย) ติดไว้หน้าประตูจริงครบทั้ง 23 Prefab ตึก/บ้าน เดินชนแล้วกด **`[E]`** วาร์ปเข้าห้อง
     - ใช้ `CGround` แมพกลางเดิมเพียง 1 แมพและซ่อน 8 แมพข้างเคียง พร้อมแก้ `DayNightManager` (`keepWorldEdgePureBlack = true`) และ `AtmosphericLightingController` ไม่ให้ย้อมขอบโลกเป็นสีคราม ทำให้รอบนอกดำสนิท `#000000`
     - รองรับ **JSON Interior Patterns 10 แบบ** (29 ชั้นรวม) ที่จับคู่จำนวนชั้น 2–4 ชั้นตามโมเดลตึกและปรับ Seed กลับด้าน/เฉดสีไม่ให้บ้านซ้ำกัน
  2. **กำแพงด้านในพร้อมหน้าต่าง 3 บานซิงค์เวลาภายนอก + ระบบช่องประตู 3 ทิศ & บันไดวาร์ป**:
     - สร้าง `InteriorWindowDayNightController` ติดหน้าต่าง 3 บานบนกำแพงหลัง (`+Z`) แสดงสีท้องฟ้าสดตาม `DayNightManager` (กลางวันฟ้าใส/แสงแดดส่องพื้น, เย็นส้มทอง, กลางคืนน้ำเงินเข้ม/แสงจันทร์ส่องพื้น) พร้อมลำแสงและ SpotLight ส่องลงพื้นห้อง
     - ระบบช่องประตู 3 ทิศ (**ซ้าย `-X` / หน้า `-Z` / ขวา `+X`**): ชั้น 1 สุ่มเปิด 1 ใน 3 ช่องเป็นทางเข้า-ออก (`BuildingExitPortal`) ส่วนอีก 2 ช่องที่เหลือใช้สำหรับวาง **บันไดขึ้น/ลง (`BuildingStairsPortal`)** วาร์ปไปชั้น 2–4
  3. **บันทึกความคืบหน้าภายในบ้านถาวรลงไฟล์ JSON (`InteriorProgressSave.json`)**:
     - สร้าง `InteriorPersistenceStore` บันทึกลง `Application.persistentDataPath/InteriorProgressSave.json` จำทั้งบ้าน/ชั้นที่เข้าแล้ว, ชั้นที่เคลียร์ซอมบี้หมดแล้ว (ไม่เกิดซ้ำอีก), และของ/เงินที่เหลือในทุกตู้เก็บของภายในบ้านข้ามการเข้าออกและการเปิดเกมใหม่
  4. **เฟอร์นิเจอร์ใหม่ 30 ชิ้น (`BUILD0024`–`BUILD0053`) + ไอเทมพืชกินได้ 5 ชนิด (`ITEM0092`–`ITEM0096`)**:
     - ครบทุกประเภท: ตู้เก็บของ 2 แบบ (ตู้เสื้อผ้า 24 ช่อง, ตู้เหล็ก 30 ช่อง), โต๊ะคราฟต์ 2 แบบ, เก้าอี้ 2 แบบ + โซฟานั่งฟื้น Sanity, เตียงนอนเดี่ยว, **วิทยุ Analog ฟังเพลงได้จริง 3 คลื่น FM**, ไฟตั้งโต๊ะ/โคมตั้งพื้น/เตาผิง/ทีวีเปิด-ปิดได้, หม้อทำอาหาร (Placeholder), **กระถางพืชสี่เหลี่ยม 5 ชนิด** (`Fresh Lime`, `Potato`, `Ripe Tomato`, `Sweet Carrot`, `Strawberry`) โตและเก็บเกี่ยวลงกระเป๋าได้จริง, ตู้เย็น, ตู้ยา, จุดปฐมพยาบาลฮีล +25 HP, ชั้นหนังสือ, ชั้นวางอาวุธ, เคาน์เตอร์ครัว, โต๊ะอาหาร/โต๊ะกลาง, พรม, เฟิร์น และถังขยะ
  5. **Co-op แยกชั้นอัตโนมัติ**:
     - เข้ารหัส `interiorId = buildingId * 10 + floorIndex` ซิงค์ผ่าน `PlayerStateNetPayload`, `ProjectileFireNetPayload`, `MeleeAttackNetPayload`, `NetworkEnemyBridge`, และ `NetworkLootManager` แยกผู้เล่น กระสุน ซอมบี้ และตู้ลูทแม่นยำทุกชั้น (`COMPILE_EXIT:0 ERR_COUNT:0`, `THAI_CHARS:0`)

---

## 29. Mystery Ammo Box + Flamethrower Gas/VFX + 4 สกิลคลิกขวา Legendary Artifact + แท็บคราฟต์ Artifact + ซ่อมแอนิเมชันบอสซอมบี้ + ซิงค์ Co-op เก็บของบินเข้าตัว & ล้างข้อความไทยใน UI
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - Mystery Ammo Box & Flamethrower Gas / Cone Fire / Fireball VFX:
    - [`Assets/Scripts/Runtime/Player/PlayerInventory.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerInventory.cs), [`Assets/Scripts/Runtime/Combat/LootDropper.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/LootDropper.cs), [`Assets/Scripts/Runtime/Player/LootContainer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/LootContainer.cs), [`Assets/Scripts/Runtime/Combat/FlamethrowerConeVfx.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/FlamethrowerConeVfx.cs), [`Assets/Scripts/Runtime/Combat/FlamethrowerFireballVfx.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/FlamethrowerFireballVfx.cs), [`Assets/Scripts/Runtime/Combat/Projectile.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/Projectile.cs), [`Assets/Scripts/Runtime/Combat/ObjectPoolManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/ObjectPoolManager.cs)
    - [`ITEM0103_FlamethrowerGas.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/ItemData/ITEM0103_FlamethrowerGas.asset), [`VFX_FlamethrowerConeFire.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/VFX/VFX_FlamethrowerConeFire.prefab), [`FlamethrowerFireballPrefabs.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Item/FlamethrowerFireballPrefabs.prefab), [`PlayerPrefabs.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Character/PlayerPrefabs.prefab)
  - 4 Legendary Right-Click Skills, Artifact Drop/Crafting & Free Shop Cheat:
    - [`Assets/Scripts/Runtime/Player/PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`Assets/Scripts/Runtime/Combat/WeaponArtifactManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/WeaponArtifactManager.cs), [`Assets/Scripts/Runtime/Data/CraftingDatabase.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/CraftingDatabase.cs), [`Assets/Scripts/Runtime/UI/CraftController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/CraftController.cs), [`Assets/Scripts/Runtime/UI/HUDNavigationManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/HUDNavigationManager.cs), [`Assets/Scripts/Runtime/UI/WeaponUpgradeUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/WeaponUpgradeUI.cs), [`Assets/Scripts/Runtime/UI/ShopUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/ShopUI.cs), [`Assets/Scripts/Runtime/Combat/BossSpawnerRuntime.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BossSpawnerRuntime.cs)
    - `ART231_Flamethrower_13_InfernoFireballCore`, `ART232_Knife_13_KnifeHook`, `ART233_BaseballBat_13_BatBoomerang`, `ART234_Katana_13_RipperCombo` (รวมทั้งหมด **234 Artifacts** ใน `ItemDatabase.asset`)
  - Boss Zombie Animation & Balance + Co-op Network Polish:
    - [`Chibi_ZombieBoss_Rigged.fbx.meta`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedModels/Zombies/Chibi_ZombieBoss_Rigged.fbx.meta), [`Chibi_ZombieBoss_Controller.controller`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Image/Animation/Chibi_ZombieBoss_Controller.controller), [`ChibiZombieModelBuilder.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/ChibiZombieModelBuilder.cs), [`ZombieAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/ZombieAI.cs), [`BaseEnemyAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BaseEnemyAI.cs)
    - [`CollectibleItem.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/CollectibleItem.cs), [`NetworkLootManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkLootManager.cs), [`NetworkPlayerBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkPlayerBridge.cs), [`PlayerController.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/PlayerController.NetHook.cs), [`Gameplay_3D.unity`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scenes/Gameplay_3D.unity)
- **รายละเอียดการพัฒนา**:
  1. **Mystery Ammo Box + กระสุน Flamethrower Gas & กรวยไฟ + ปิดตากระสุนโลหะ**:
     - กล่องกระสุนที่ดรอปจากมอนและรถสุ่มดรอปเป็น `"Ammo"` จำนวน **1–3 กล่อง** เมื่อเก็บจะสุ่มชนิดปืนและแจกกระสุน **30% ของแม็กกาซีน** (ปัดเศษมาตรฐาน `< .5` ปัดลง, `>= .5` ปัดขึ้น เช่น Shotgun 7 → 2) ยกเว้น **Crossbow** สุ่มพิเศษ **1–5 ดอก (Bolts)**
     - สร้างกระสุน **`Gas Canister`** (`ITEM0103_FlamethrowerGas`) สำหรับ Flamethrower พร้อม Particle Effect เปลวไฟทรงกรวย **`VFX_FlamethrowerConeFire`** ที่หมุนตามทิศเมาส์ เปิด/ปิดอัตโนมัติตอนพ่น และตั้ง `visualId = "FlameCone"` ปิดตาโมเดลกระสุน/Trail/Flash ของ Flamethrower ให้เห็นแต่กรวยไฟล้วนๆ
  2. **4 สกิลคลิกขวาของ Legendary Artifacts (CD 5 วินาทีทุกอัน) + ซิงค์ Online Co-op**:
     - **`Inferno Fireball Core` (Flamethrower)**: ชาร์จ 2 วิ ใช้แก๊ส 10 ยิงบอลเพลิงพุ่งตรง 20m ดาเมจ 8.5x ทะลุทุกตัว พร้อม Object Pool `"FlamethrowerFireball"` และ Material ไฟฟุ้ง (`Sprites/Default` ไม่เป็นสีชมพูใน URP)
     - **`Knife Hook` (Knife)**: ขว้างมีดติดเชือก 10m พร้อมท่าแทง **`Slash3`** ดึงศัตรูพุ่งกลับมาหาผู้เล่น (บอสกันสถานะ `BOSS IMMUNE`) พร้อม Host-Authoritative pull ใน Co-op
     - **`Bat Boomerang` (Baseball Bat)**: ขว้างไม้เบสบอลหมุนวนวงกลมด้านหน้าระยะตี x2.5
     - **`RipperCombo` (Katana)**: ฟันชุด 3 Hit ต่อเนื่อง (`Slash1 → Slash2 → Slash3` Finisher)
  3. **ระบบดรอป & แท็บคราฟต์ Artifact (`Cat7`) + แก้ 4 ปุ่ม HUD (`U / I / C / ESC`) + Cheat Menu (`F1`) & Free Shop**:
     - อัตราดรอป Artifact: **บอส 50%** (`Common 50% / Rare 30% / Legendary 20%`), **มอนทั่วไป 5%** (`Common 80% / Rare 20%`, ไม่ดรอป Legend) — Host สุ่มดรอปเพียงเครื่องเดียวใน Co-op
     - แท็บคราฟต์ `Artifact` แสดงทุกชิ้นแบบไม่ซ้ำ (โหมดปกติกรองเฉพาะของที่ใส่ได้กับอาวุธในกระเป๋าและเฉพาะ Common/Rare; ใช้ไอคอนสายฟ้าสีเหลืองชั่วคราว) และเพิ่มปุ่ม Cheat **`Unlock Legend Artifact Craft`** ในเมนู `F1` เพื่อโชว์/ค้นหา Artifact ทุกชิ้นรวมถึง Legendary ขึ้นหน้าแรก
     - แก้ปุ่มมุมขวาล่างทั้ง 4 ปุ่ม (`U`, `I`, `C`, `ESC`) ให้สลับเปิด/ปิดได้สมบูรณ์ไม่ค้าง, แก้ `WeaponUpgradeUI` (`hudRoot` → `WeaponUpgradePanel`) + ผูก `SceneManager.sceneLoaded` ให้เปิดได้จากทุกซีน
     - อัปเกรด **`Free Shop ($0)`** ใน `ShopUI`: เมื่อเปิด Cheat จะปลดล็อก **กระสุนจริงทั้ง 6 ชนิดขึ้นหน้าแรก + อาวุธครบ 19 ชิ้น** ซื้อฟรี `$0` (เมื่อปิดจะขายเฉพาะของเดิมตามราคาปกติ 100%)
  4. **ซ่อม Animation บอสซอมบี้ (`ZombieLeader`) ครบทั้ง 10 คลิป + ปรับสมดุล `ZombieTank` & Spitter**:
     - แก้ `Chibi_ZombieBoss_Rigged.fbx.meta` ที่ค้าง `takeName: Chibi_Base_Rig|...` ให้ตรงกับ Take จริง **`Chibi_ZombieBoss_Rig|...`** ทั้ง 10 คลิป (`MISSING_TAKES: 0`), เพิ่ม State **`Leap`** & **`Spit`** ใน `Chibi_ZombieBoss_Controller.controller`, และขยายระยะทริกเกอร์ `Slash1`/`Slash2` ตามขนาด Collider ให้บอสตัวใหญ่ฟาดท่าตีติดครบทุกท่า
     - ปรับ HP `ZombieTank` เป็น `1500` (ตัด Rage Mode เหลือเฉพาะบอส) และซิงค์ความเร็วกระสุน `ZombieSpitter`/`AlienSpitter` เท่าปืนพก (`50 m/s`, `ContinuousDynamic`)
  5. **Co-op Visual เก็บของบินเข้าตัวเพื่อน + ล้างภาษาไทยออกจาก UI & ItemData ทั้งหมด**:
     - เพิ่ม `CollectibleItem.CollectWithVisualFlyTo(Transform)` ใน `NetworkLootManager` ให้เห็นไอเทมหมุนย่อขนาดบินดูดเข้าตัวเพื่อนร่วมทีมแทนการหายวับไปเฉยๆ (Anti-Dupe 100%)
     - ตัดคำนำหน้า `[Rarity]` ออกจากชื่อสูตร Artifact และแปลงคำอธิบายใน **234 Artifacts + 53 ItemData + UI Scripts ทั้งหมด** เป็นภาษาอังกฤษล้วน (`DB_THAI: 0`, `UI_THAI: 0`) เพื่อให้ฟอนต์ `Teko SDF` แสดงผลคมชัดครบทุกตัวอักษร

---

## 28. ระบบ Online Co-op Downed/Revive + ซิงค์เวลากลางวัน-กลางคืน + ถอดปุ่มโกง/เสกของ + Weapon Artifacts ครบ 230 ชิ้น (4C / 2R / 1L)
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - Online Co-op Downed / Revive & Day/Night Sync:
    - [`Assets/Scripts/Runtime/Network/Core/PlayerRegistry.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/PlayerRegistry.cs), [`Assets/Scripts/Runtime/Network/Core/EmpireNetworkManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/EmpireNetworkManager.cs), [`Assets/Scripts/Runtime/Managers/DayNightManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/DayNightManager.cs), [`Assets/Scripts/Runtime/Player/PlayerHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerHUD.cs), [`Assets/Scripts/Runtime/Network/Bridges/NetworkStageSyncManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkStageSyncManager.cs)
  - Debug Hotkey Cleanup:
    - [`Assets/Scripts/Runtime/Combat/BossSpawnerRuntime.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BossSpawnerRuntime.cs), [`Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs), [`Assets/Scripts/Runtime/UI/CraftController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/CraftController.cs)
  - Weapon Artifacts System & 230 Assets:
    - [`Assets/Scripts/Runtime/Data/ItemData.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/ItemData.cs), [`Assets/Scripts/Runtime/Combat/WeaponArtifactManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/WeaponArtifactManager.cs), [`Assets/Scripts/Runtime/Combat/DamageCalculator.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/DamageCalculator.cs), [`Assets/Scripts/Runtime/Combat/Projectile.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/Projectile.cs), [`Assets/Scripts/Runtime/Player/PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`Assets/Scripts/Runtime/UI/WeaponUpgradeUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/WeaponUpgradeUI.cs)
    - [`Assets/Resources_Addressable/Database/ItemDatabase.asset`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Database/ItemDatabase.asset) & `Assets/Resources_Addressable/Database/ItemData/Artifacts/` (230 `.asset` files)
    - [`Tools/Generate_All_228_Weapon_Artifacts.ps1`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Generate_All_228_Weapon_Artifacts.ps1), [`Docs/weapon-artifacts-catalog.md`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Docs/weapon-artifacts-catalog.md), [`Docs/planned-features-stash-and-weapon-mod.md`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Docs/planned-features-stash-and-weapon-mod.md)
- **รายละเอียดการพัฒนา**:
  1. **ระบบ Online Co-op ล้มรอเพื่อนชุบ (No Premature Game Over)**:
     - ในโหมดออนไลน์ หากผู้เล่นตายแต่ยังมีเพื่อนในทีมรอดชีวิตอยู่ (`PlayerRegistry.HasAnyOtherAlivePlayer`) จะไม่เด้งหน้าต่าง Game Over / ไม่ให้กด Retry ข้ามเพื่อน แต่เข้าสู่สถานะล้มรอเพื่อนมาชุบผ่าน `NetPacketType.ReviveAction` และจะขึ้น Game Over เฉพาะเมื่อตายหมดทีมเท่านั้น
  2. **ซิงค์เวลากลางวัน-กลางคืนออนไลน์ (`NetPacketType.DayNightTimeSync`) & ถอดปุ่มลัดเสกของ/โกงทั้งหมด**:
     - Host ส่งเวลาและจำนวนวันใน `DayNightManager` ซิงค์ให้ Client ทุกเครื่องและผู้เล่นที่เข้าห้องทีหลังตรงกันตลอดเวลา
     - ถอดคีย์ลัดเสกบอส/เสกอีเวนต์/คราฟต์ฟรี (`T`, `F1`, `N`, `K`, `F9`, `Shift+F9`, `toggleFreeCraftKey`) ออกจาก Runtime เพื่อป้องกันกดโดนระหว่างเล่นจริง
  3. **Weapon Artifacts ครบ 230 ชิ้น (ไม่รวมระบบธาตุ พิษ/ไฟ/น้ำแข็ง/ช็อต) + กติกาจำกัดระดับ (4C / 2R / 1L)**:
     - สร้าง `ItemData` Asset จริงครบ **230 ชิ้น** และลงทะเบียนใน `ItemDatabase.asset` (322 รายการ, ซ้ำ 0):
       - **19 อาวุธ × 12 ชิ้นเฉพาะตัว = 228 ชิ้น** (Ranged 9, Melee 9, Throwing 1 — สัดส่วนอาวุธละ `4 Common / 6 Rare / 2 Legendary`)
       - **2 ชิ้น Universal Ranged Rare** (ใส่ได้กับปืนทั้ง 9 ชนิด): **`Double-Tap Trigger`** (กดยิง 1 ทีออก 2 ทีติดกันโดยไม่เสียกระสุนเพิ่ม) และ **`Heavy Caliber Shell`** (ขยายขนาดกระสุนและ Hitbox ใหญ่ขึ้น **2.5 เท่า** ช่วยยิงศัตรูตัวเล็กอย่างหมาโดนง่ายขึ้น)
     - บังคับกติกาต่อ 1 อาวุธใน `WeaponArtifactManager` & `WeaponUpgradeUI`: **Common 0–4 ใบ**, **Rare สูงสุด 2 ใบ (1–2 ใบ)**, **Legendary 1 ใบเท่านั้น** พร้อมแสดงโควตาสดบน UI และรองรับการลากวางทับช่องระดับเดิมเพื่อสลับใบ
     - ผูกค่าโบนัสทุกตัวใช้งานจริงใน Combat ทั้งยิง/ฟัน/ระเบิด (Damage, Damage%, Multi-Shot/Multi-Throw, Echo Burst, Bullet Size x2.5, Fire Rate/Attack Speed, Mag, Reload, Range, Pierce, Full-Auto, Crit Chance/Damage, Knockback, Stagger, Lifesteal On-Hit, Ammo Save) และจดตารางนับจำนวนครบทุกอาวุธใน `Docs/weapon-artifacts-catalog.md`

---

## 27. ระบบ Key-Only Hint & DialogHint + คลังเก็บของ (`StorageUI`) + ปรับแต่งอาวุธ Artifact 4 ช่อง (`WeaponUpgradeUI` & `ArtifactSlotUI`) + กันกระเป๋าเต็ม & ซิงค์ Online ครบชุด
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - Hint & DialogHint UI:
    - [`Assets/Scripts/Runtime/UI/LootUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/LootUI.cs), [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs), [`RandomStageEventManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs), [`FleeingSurvivorRunner.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/FleeingSurvivorRunner.cs), [`NPCController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NPCController.cs)
  - Storage System:
    - [`Assets/Scripts/Runtime/UI/StorageUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/StorageUI.cs), [`StorageCrateBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/StorageCrateBuilding.cs), [`LootContainer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/LootContainer.cs), [`InventoryItemSlot.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/InventoryItemSlot.cs)
  - Weapon Artifact Modification System:
    - [`Assets/Scripts/Runtime/Combat/WeaponArtifactManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/WeaponArtifactManager.cs), [`WeaponUpgradeUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/WeaponUpgradeUI.cs), [`ArtifactSlotUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/ArtifactSlotUI.cs), [`ItemData.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/ItemData.cs), [`HUDNavigationManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/HUDNavigationManager.cs)
  - Crafting / Pickup Full-Bag Guards & Backpack Expansion:
    - [`Assets/Scripts/Runtime/UI/CraftController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/CraftController.cs), [`CraftThumbnail.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/CraftThumbnail.cs), [`CraftDescriptionPanel.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/CraftDescriptionPanel.cs), [`CollectibleItem.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/CollectibleItem.cs), [`ShopUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/ShopUI.cs), [`PlayerInventory.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerInventory.cs)
  - Online Co-op Sync:
    - [`NetworkLootManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkLootManager.cs), [`NetworkBuildingSyncManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkBuildingSyncManager.cs), [`NetworkPlayerBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkPlayerBridge.cs), [`NetDataModels.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Data/NetDataModels.cs)
- **รายละเอียดการพัฒนา**:
  1. **Interaction Hint แบบปุ่มล้วน (Key-Only) + `DialogHint` สำหรับ Event & NPC พูด + แอนิเมชันลอยนุ่มๆ**:
     - แก้ Hint เป็นแสดงเฉพาะปุ่มกด (`E`, `E,Q`, `Q`, `SPACE`, `E,SPACE`) โดยแสดง `SPACE` เมื่อพร้อมกระโดดข้ามรถ/มอเตอร์ไซค์ (`CanVehicleVaultAhead`) และ `E` ตอนอยู่หน้าจุดวาร์ป (`TransitionPortal`)
     - เพิ่ม Ref แยก `dialogHintPanel` / `dialogHintText` ใน `LootUI` สำหรับแสดงข้อความตอนเกิด Stage Event และตอน NPC พูด (ทั้ง NPC ทั่วไปและ Maya วิ่งหนี)
     - จัดตำแหน่ง Hint ผ่าน `RectTransformUtility.ScreenPointToLocalPointInRectangle` **ก่อน** `SetActive(true)` เพื่อแก้ปัญหากระพริบ/วาป 1 เฟรม และเพิ่มแอนิเมชันลอยขึ้น-ลง `0 → 15 → 0` ใน `LateUpdate()`
  2. **ระบบคลังเก็บของ 2 ฝั่ง (`StorageUI` + `Storage_HUD` + `StorageCrateBuilding`)**:
     - ผูกหน้าต่าง `Storage_HUD` (ฝั่งซ้าย `Inventory` / ฝั่งขวา `Storage`) พร้อมแบ่งหน้าอิสระทั้งสองฝั่ง และเชื่อมปุ่ม **`[E]`** บน `StorageCrateBuilding`
     - รองรับทั้ง **กดปุ่ม** (`DEPOSIT` / `WITHDRAW`) และ **Drag & Drop ข้ามฝั่ง** — คลิก/ลากปกติย้าย **1 ชิ้น**, กด **`Alt` ค้าง + คลิก/ลาก** ย้าย **ทั้งหมดของไอเทมชิ้นนั้น**
     - รวม Stack อัตโนมัติ, เช็กความจุ, ปลดอาวุธอัตโนมัติเมื่อฝากอาวุธที่ถืออยู่จนหมดกระเป๋า, และอัปเดตฝาหีบเปิด-ปิดตามสถานะหน้าต่าง
  3. **ระบบปรับแต่งอาวุธ & ติดตั้ง Artifact 4 ช่อง (`WeaponUpgradeUI` + `ArtifactSlotUI` + `WeaponArtifactManager`)**:
     - เพิ่ม `ItemType.Artifact` และ `ArtifactModConfig` ใน `ItemData` (รองรับ Double-Shot/Multi-Pellet, Damage +/%, Fire Rate, Magazine Size, Reload Speed, Range, Pierce, Full-Auto และกรองรายชื่ออาวุธที่รองรับ)
     - `WeaponUpgradeUI` ดึงรายชื่อ **Weapon** และ **Artifact** จากกระเป๋า `PlayerInventory` โดยตรง พร้อมสคริปต์เฉพาะ **`ArtifactSlotUI`** สำหรับช่อง `A1 - A4` รองรับลากเข้าเพื่อใส่, ลากออกเพื่อถอด, ลากสลับช่อง `A1..A4`, และคลิกเพื่อถอดคืนกระเป๋า
     - เชื่อมค่าโบนัส Artifact เข้าสู่การยิงจริง (`ShootWeapon`), รีโหลด (`TryStartReload`), ยิงอัตโนมัติ, และการฟันระยะประชิด (`MeleeAttack`)
  4. **ระบบกันกระเป๋าเต็มครบทุกช่องทาง + เพิ่มช่องกระเป๋าเริ่มต้น `+7` ช่องให้ทุกตัวละคร**:
     - **Craft (`CraftController`, `CraftThumbnail`, `CraftDescriptionPanel`)**: จำลองการหักวัตถุดิบก่อนคราฟต์ หากกระเป๋าไม่มีที่ว่างสำหรับ Weapon / Consumable / Item จะปิดปุ่มคราฟต์ (สีเทา), แจ้งเตือน `Inventory Full`, และห้ามคราฟต์ก่อนหักวัตถุดิบ (พร้อม safety rollback)
     - **เก็บของ (`CollectibleItem`, `PlayerController`, `LootUI`, `ShopUI`)**: กระเป๋าเต็มจะไม่ดูดแม่เหล็กเข้าตัว (และปล่อยวางคืนพื้นทันทีหากเต็มกลางทาง), เช็ก `CanAddItem(name, qty)` ก่อน Network Claim, และแสดงข้อความ `INVENTORY FULL!`
     - **เพิ่มช่องกระเป๋าเริ่มต้น `+7` ช่อง** ให้ทุกตัวละคร (`CHAR_01`–`CHAR_07` และ `PlayerConfig`: `18–30` → **`25–37`** ช่อง) พร้อมขยายเพดาน Clamp เป็น `50` ช่อง
  5. **ครอบคลุมระบบ Online Co-op ครบทุกส่วน**:
     - ซิงค์ `StorageUI` เรียลไทม์เมื่อเพื่อนฝาก/ถอนกล่องเดียวกัน, อัปเดตกล่องเก็บของข้ามห้อง (`BuildingManager.ActiveBuildings`), และส่งข้อมูลของในคลังให้ Client ที่เข้าห้องทีหลัง (`SendAllCachedContainersToClient`)
     - ขยาย `ProjectileFireNetPayload` ซิงค์ `pelletCount`, `spreadAngle`, `canPierce`, `visualId` ให้เพื่อนเห็นกระสุน Multi-Pellet/Double-Shot/Pierce จาก Artifact ตรงกันทุกจอ + รีเซ็ต Artifact เมื่อจบ/ออกห้อง
     - ป้องกันของหายในโหมด Online เมื่อ Client กระเป๋าเต็มระหว่างรอ `LootClaimResult` (โยนคืนพื้นผ่าน Host อัตโนมัติ) และแก้ทุกจุดให้ใช้ `PlayerRegistry.LocalPlayer` แทนการหา Tag `"Player"`

---

## 26. รีโมเดล Alien 5 สายพันธุ์ + บอส Zombie (`Ancient Homunkulus`) + สลับพฤติกรรม/โมเดล `ZombieTank` + ปรับสมดุล HP & กระสุนศัตรู
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - Blender Scripts:
    - [`Tools/Create_Aliens_Smart_And_Hook.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Aliens_Smart_And_Hook.py)
    - [`Tools/Create_Alien_Normal_TekeTeke.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Alien_Normal_TekeTeke.py)
    - [`Tools/Create_Alien_Invisible_Enderman.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Alien_Invisible_Enderman.py)
    - [`Tools/Create_Alien_Crawler.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Alien_Crawler.py)
    - [`Tools/Create_Zombie_Boss_Homunkulus.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Zombie_Boss_Homunkulus.py)
    - [`Tools/Create_Zombie_Spitter_And_Tank.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Zombie_Spitter_And_Tank.py)
  - Runtime & Editor Scripts:
    - [`Assets/Scripts/Editor/AlienModelBuilder.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/AlienModelBuilder.cs) & [`Assets/Scripts/Editor/ChibiZombieModelBuilder.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/ChibiZombieModelBuilder.cs)
    - [`Assets/Scripts/Runtime/Combat/ZombieAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/ZombieAI.cs), [`RobotAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/RobotAI.cs), [`AlienAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/AlienAI.cs), [`Projectile.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/Projectile.cs)
- **รายละเอียดการพัฒนา**:
  1. **รีโมเดล Alien ครบ 5 สายพันธุ์พร้อม Rig & Animations**:
     - **`AlienSmart`**: โดมหลอดไฟแก้วใส URP Transparent มองเห็นสมองเอเลี่ยนเต้นตุบๆ + เส้นประสาทเรืองแสง, ตาเดียวสีเหลือง, 4 ขาแมงมุม + 2 มือกรงเล็บ โทนม่วง-น้ำเงิน-เขียวมะนาว
     - **`AlienHook`**: กะโหลกเอเลี่ยนยาว, ฐานหนวด 8 เส้น, ตาเดียว, **มือซ้ายก้ามยักษ์ยืดพุ่งคว้าได้ 2.75x** (ผูกท่า `Hook` กับ `AlienAI.ExecuteHookPull()`) และปรับโทนสีเป็นสไตล์ **`Panoptes`** (เนื้อชมพูอมส้ม-ดำเงา-ชมพูเลือด-ตาขาว)
     - **`AlienNormal`**: ทรง `Sightless Worm` หัวโตไร้ตา ปากเขี้ยวใหญ่มีน้ำลายยืด ไม่มีขา แต่ยืดลำตัวไปข้างหลังยาวเหมือน **จระเข้ไร้ขา** + ท่าเดิน/วิ่งคลานลากตัวด้วย 2 มือแบบ **ผีเทเกะเทเกะ (`Teke Teke`)**
     - **`AlienInvisible`**: ทรงตัวสูงผอมยาวสีดำสนิทสไตล์ **Enderman** (~2.92 ม.) ตาเดียวเรืองแสงสีม่วง + หนวดหลังหัวแบบ **จอมมารบูยาวถึงระดับก้น** พร้อมอัปเกรดระบบล่องหน 3D ใน `AlienAI.HandleInvisibilityFade()` ให้ตัวจางพรางตัวแต่ลูกตาเรืองแสงวาวในความมืด
     - **`AlienCrawler`**: เอเลี่ยนคลาน 4 ขาขนสีน้ำตาล ตาเดียวโปนใหญ่ หางม้วน พร้อม **กรงเล็บยาวมากทั้ง 4 เท้า** และ **ลิ้นสีแดงยาวพิเศษ** ริก 3 ข้อสะบัดตามการวิ่ง/โจมตี
  2. **รีโมเดลบอสซอมบี้ (Slash Top-Hat Brute + ปรสิตหนวดปลาหมึกสีชมพูบนหลัง) & สลับพฤติกรรม/โมเดลกับ `ZombieTank`**:
     - **บอส `ZombieLeader`**: รีโมเดลใหม่เป็น **ร็อคสตาร์ซอมบี้หมวกทรงสูง (Slash Top-Hat + ผมหยิกดำฟู + แว่นกันแดด + แขนกอลิล่าใหญ่ 2 ข้าง ไม่มีกีตาร์ + ท่าเดินหลังค่อม + ปรสิตหนวดปลาหมึก 8 เส้นสีชมพูเนื้อ/เลือดหมูบนหลัง)** พร้อมชุดพฤติกรรมใหม่: **เสกลูกน้อง + กระโดดวิถีโค้งทับ (`Leap` ไม่ใช่พุ่ง!) + พ่นกรด (`Spit` 3 ทิศตอน Rage) + Ground Stomp**
     - **`ZombieTank`**: ย้ายพฤติกรรมบอสซอมบี้เดิมทั้งหมด (พุ่ง Charge + Ground Stomp AOE + Rage Mode) **ยกเว้นเสกลูกน้อง** มาใส่ `ZombieTank` พร้อมนำโมเดลบอสเดิม (`Chibi_ZombieBoss_Legacy_Rigged.fbx`) มาใช้กับ `ZombieTank.prefab` และเก็บรักษาโมเดล Tank กอลิล่า (`Chibi_ZombieTank_Rigged.fbx`) ไว้ในโปรเจกต์เผื่อใช้งานต่อ
     - เพิ่ม `ZombieSpitter` และ `ZombieTank` เข้า Object Pool + Spawn Configs ของ `Gameplay_3D.unity` และ Ambush Event ใน `RandomStageEventManager.cs`
  3. **แก้ Texture ผิวดินน้ำมันศัตรูทุกตัว (Triplanar PBR Shader + 6 ชุด Texture/Normal Map) & เร่ง Animation ศัตรูสายไว +30%**:
     - สร้าง Shader [`TheLastEmpire_EnemyDetailLit.shader`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Shaders/TheLastEmpire_EnemyDetailLit.shader) (URP Triplanar Object-Space Albedo Detail + Normal Perturbation + Micro-Cavity) และสคริปต์ [`EnemyPbrMaterialUpgrader.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/EnemyPbrMaterialUpgrader.cs) สร้าง Texture 512×512 ไร้รอยต่อ 6 ชุด (`OrganicFlesh`, `ChitinBio`, `FurHair`, `WornCloth`, `BrushedMetal`, `BoneClaw`) อัปเกรด Material ศัตรูทุกตัว (Zombies, Aliens, Robots) แก้ปัญหาผิวดินน้ำมัน/พลาสติกเรียบ
     - อัปเดต [`BaseEnemyAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BaseEnemyAI.cs) เร่งความเร็วท่าเดิน/วิ่ง (`Walk`/`Run`) ของศัตรูที่เคลื่อนที่ไว (`moveSpeed >= 3.5f`) ขึ้นอีก **+30%** (`1.30x`) อัตโนมัติ
  4. **ปรับสมดุล Combat (HP, Projectile Speed, Robot Gunner 5-Round Burst) & มาตรฐาน UI ชื่อ/เลือด**:
     - **ความเร็วกระสุนศัตรู (`Projectile.cs`, `RobotAI.cs`, `ZombieAI.cs`, `AlienAI.cs`)**: ปรับความเร็วกระสุนของศัตรูทุกตัวเป็น **`50f`** เท่ากระสุนผู้เล่น (`BulletPrefabs.prefab`)
     - **`RobotGunner`**: ปรับการยิงเป็นชุด **Burst ทีละ 5 นัด** (ห่างกัน 0.12 วิ) แล้วสุ่มเว้นช่วงพัก **`1 - 3 วินาที`** ก่อนยิงชุดใหม่
     - **ปรับสมดุลเลือด (HP) ศัตรูทุก Prefab**: บอสทุกตัว (**×2**: `ZombieLeader` 3000, `AlienLeader` 2800, `RobotLeader` 3200), ศัตรูทั่วไป (**+30%** ครบทุกตัว), **ยกเว้น `ZombieBoomer`** (คงเดิม 500)
     - **มาตรฐาน `Name_text` & `Health_text` ครบทั้ง 24 Prefab**: ตั้งค่า RectTransform (`Width 300, Height 50`) และ TextMeshPro (`Teko SDF`, `Bold`, `Auto Size 18–36`, สีขาว, ล้างข้อความค้าง) ตรงกันทุก Enemy, Player, และ NPC

---

## 25. โมเดล 3D Chibi Anime NPC ใหม่ 3 ตัว & ระบบสร้างโมเดลผู้เล่นจาก Character SO โดยตรง
- **สคริปต์ & แอสเซ็ตที่เกี่ยวข้อง**:
  - [`Tools/Create_Custom_3_NPCs.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Custom_3_NPCs.py)
  - [`Assets/Scripts/Editor/NpcCustomModelsAutoSync.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/NpcCustomModelsAutoSync.cs)
  - [`Assets/Scripts/Runtime/Player/PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs)
  - [`Assets/Scripts/Editor/PlayerCharacterModelListSetup.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/PlayerCharacterModelListSetup.cs)
  - Prefabs: `NPC_Elena_Medic_Rigged.prefab`, `NPC_Maya_Scout_Rigged.prefab`, `NPC_Roy_Veteran_Rigged.prefab` (ใน `Assets/Resources_Addressable/Prefabs/Character/`)
- **รายละเอียดการพัฒนา**:
  1. **ปั้นและแทนที่โมเดล 3D Chibi Anime NPC 3 ตัวใหม่** (Rig 18 กระดูก `Chibi_Base_Rig` + 11 แอนิเมชัน + Texture ใบหน้า 1024×1024 และผม 512×512 + URP Lit Materials Remap อัตโนมัติ พร้อมรักษา Prefab GUID เดิม):
     - **`NPC_Elena_Medic_Rigged`**: สาวสตรีทเทคผมบ๊อบดำ หูฟังเหลือง ตาสีม่วงลาย X-Sparkle หัวใจแดงใต้ตา แจ็คเก็ตเหลืองปกขนฟูขาว อาร์มหมี เข็มขัดแดงพร้อมขวดน้ำยา 3 สี (ฟ้า/เขียว/ชมพู) และรองเท้าผ้าใบขาว
     - **`NPC_Maya_Scout_Rigged`**: สาวโกธิคสไตล์ `P4NDORA` ผมบ๊อบดำเรียบหน้าม้าตรง ปากแดงเข้ม โช้คเกอร์ดำห่วงเงิน เดรสสั้นสายเดี่ยวสีดำขอบระบาย สร้อยข้อมือจี้แดง และบูทดำหัวเข็มขัดเงิน
     - **`NPC_Roy_Veteran_Rigged`**: สาวไซเบอร์เทคหางม้าสีฟ้า ตาสีม่วง ต่างหูห่วงทอง ปลอกคอไซเบอร์ดำแถบเหลือง เสื้อครอปขาว ปลอกแขนดำ-เหลือง กางเกงขาสั้นดำแถบข้างเหลือง และบูทสูงขอบเหลือง
  2. **ระบบเสกโมเดลผู้เล่นจาก `CharacterData` SO เข้า `PlayerPrefabs/Model` อัตโนมัติ**:
     - ปรับโครงสร้าง `PlayerPrefabs` ให้ไม่ต้องเก็บโมเดลตัวละครทั้ง 7 ตัวซ้ำไว้ใต้ `Model` อีกต่อไป โดยให้ `PlayerController.ApplySelectedCharacterModel()` ดึง `CharacterData.characterModelPrefab` จากไฟล์ SO (`CHAR_01`–`CHAR_07`) มา `Instantiate` ไว้ใต้ `PlayerPrefabs/Model` พร้อมตั้งค่ามาตรฐาน `Position = (0, -0.6, 0)`, `Rotation = (0, 0, 0)`, `Scale = (0.7, 0.7, 0.7)`
     - ปิดตาโมเดลต้นแบบ (`Chibi_Base_Rigged`) อัตโนมัติ (พร้อมดึง `AnimatorController` สำรองมาใช้หากโมเดลปลายทางไม่ได้ผูกไว้)
     - ย้ายชุดอาวุธหลัก `Model/Malee` และ `Model/Range` (ครบ 18 ชิ้น) เข้าไปในกระดูก `RightHand` ของโมเดลที่เพิ่งสร้างพร้อมรีเซ็ต Local Transform (`pos=0, rot=0, scale=1`) ป้องกันอาการอาวุธขยายสเกล 70 เท่า

---

## 24. ระบบซิงค์ Multiplayer เชิงลึก (Loot/Container, Building/Event, Drop ของจากกระเป๋า & แก้บั๊ก Trigger/Skill)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`Assets/Scripts/Runtime/Network/Bridges/NetworkLootManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkLootManager.cs)
  - [`Assets/Scripts/Runtime/Network/Hooks/RandomStageEventManager.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/RandomStageEventManager.NetHook.cs)
  - [`Assets/Scripts/Runtime/Network/Hooks/PlayerController.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/PlayerController.NetHook.cs)
  - [`Assets/Scripts/Runtime/UI/InventoryUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/InventoryUI.cs) & [`Assets/Scripts/Runtime/UI/LootUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/LootUI.cs)
  - [`Assets/Scripts/Runtime/Combat/CollectibleItem.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/CollectibleItem.cs) & [`Assets/Scripts/Runtime/Combat/ShiftAbilities.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/ShiftAbilities.cs)
  - [`Assets/Scripts/Runtime/Map/TransitionPortal.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/TransitionPortal.cs), [`CampfireBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/CampfireBuilding.cs), [`FloorBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/FloorBuilding.cs), [`SanityAuraZone.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Environment/SanityAuraZone.cs)
- **รายละเอียดการพัฒนา**:
  1. **ระบบโยนของออกจากกระเป๋า (Drag-to-Drop + Stack Drop + Manual `[E]` Pickup)**:
     - ลากไอเทมจากช่องกระเป๋าโยนออกนอกกรอบ `InventoryPanel` เพื่อโยนลงพื้นทีละ 1 ชิ้น หรือกด **`Alt + ลาก`** เพื่อโยนทั้งกองเป็นไอเทมบนพื้นเพียง 1 ชิ้นที่เก็บจำนวนเต็ม (เช่น ยา x100)
     - ของที่ผู้เล่นโยนทิ้งจะไม่ถูกดูดเข้าตัวอัตโนมัติ (`RequireManualPickup = true`) ต้องเดินเข้าไปกด **`[E]`** เพื่อเก็บเท่านั้น และซิงค์ให้ผู้เล่นคนอื่นในด่านเดียวกันเห็น/เก็บได้ผ่าน `ClientDropItemRequest`
  2. **ซิงค์การเก็บของจากรถ/กล่อง, ของดรอปจากศัตรู, Building & Stage Events ครบทุกกรณี**:
     - แก้ไข `NetworkDropId` จากตำแหน่งเริ่มต้น (`InitialSpawnPosition`) ไม่ให้เพี้ยนตอนไอเทมโดนดูด, เพิ่ม `LootSpawnBroadcast` ให้ Client เห็นของดรอปจากศัตรูตรงกัน, และให้ Client เก็บของในด่านเดี่ยวได้
     - ซิงค์สถานะของในรถ/กล่อง (`ContainerLootSync`) แบบเรียลไทม์: หาก A เปิดหน้าต่าง Loot อยู่แล้ว B หยิบของไป ช่องไอเทมฝั่ง A จะหายทันที และเก็บแคช `_syncedContainerStates` ข้ามด่านให้เพื่อนที่เดินตามเข้าด่านทีหลังเห็นรถที่ถูกรื้อไปแล้วตรงกัน
     - ซิงค์การรื้อ/ทำลายสิ่งปลูกสร้าง (`BuildingDestroyBroadcast`), ซิงค์ Event สุ่มในด่าน (`StageEventBroadcast`) พร้อมกู้คืนบรรยากาศ Event, `NomadTrader`, และของดรอปบนพื้นสำหรับเพื่อนที่ย้ายแมพเข้ามาทีหลัง (`BroadcastAllActiveStageDropsToClient`)
  3. **แก้บั๊ก Dual-Client, Overhead Name, Demolitionist Skill & Portal Trigger**:
     - แยก `_sessionSelectedCharacterId` ต่อหน้าต่าง, ซิงค์ `WorldSeed`, ปรับ `EnemyBatchSync` + `EnemyDamageRequest`, และเพิ่มป้ายชื่อผู้เล่นเหนือหัวบน `PlayerPrefabs/Canvas/Text (TMP)`
     - แก้สกิล `SatchelVaultAbility` ของ Demolitionist ให้กลิ้งไปข้างหน้า 4.5m พร้อมวาง C4 และไม่ทำดาเมจโดนตัวเอง/เพื่อนร่วมทีม
     - แก้บั๊ก **A ยืนตรงจุดวาร์ปแล้ว B กด `E` เก็บของไกลๆ แต่ B โดนวาร์ปข้ามแมพ**: ปรับ `TransitionPortal` ให้ตรวจเฉพาะ Local Player (`!IsRemotePlayer`) + เช็คระยะห่างจาก Collider จริงซ้ำ 2 ชั้น รวมถึงแก้ Trigger ของ `CampfireBuilding`, `FloorBuilding`, และ `SanityAuraZone` ให้รับเฉพาะ Local Player เช่นเดียวกัน

---

## 23. ระบบ Co-op Multiplayer 1–6 คน (LAN Netcode, `Lobby_NetCode` UI, Account Name, & Independent Grid Stage Encounter)
- **สคริปต์ & ซีนที่เกี่ยวข้อง**:
  - **Core & Transport**:
    - [`Assets/Scripts/Runtime/Network/Core/NetcodeCompatLayer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/NetcodeCompatLayer.cs)
    - [`Assets/Scripts/Runtime/Network/Core/EmpireNetworkManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/EmpireNetworkManager.cs)
    - [`Assets/Scripts/Runtime/Network/Core/LobbyRelayService.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/LobbyRelayService.cs)
    - [`Assets/Scripts/Runtime/Network/Core/PlayerRegistry.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Core/PlayerRegistry.cs)
    - [`Assets/Scripts/Runtime/Network/Data/NetDataModels.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Data/NetDataModels.cs)
  - **Partial Class Hooks**:
    - [`Assets/Scripts/Runtime/Network/Hooks/PlayerController.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/PlayerController.NetHook.cs)
    - [`Assets/Scripts/Runtime/Network/Hooks/BaseEnemyAI.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/BaseEnemyAI.NetHook.cs)
    - [`Assets/Scripts/Runtime/Network/Hooks/TransitionPortal.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/TransitionPortal.NetHook.cs)
    - [`Assets/Scripts/Runtime/Network/Hooks/GameManager.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/GameManager.NetHook.cs)
    - [`Assets/Scripts/Runtime/Network/Hooks/RandomStageEventManager.NetHook.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Hooks/RandomStageEventManager.NetHook.cs)
  - **Network Bridges**:
    - [`Assets/Scripts/Runtime/Network/Bridges/NetworkPlayerBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkPlayerBridge.cs)
    - [`Assets/Scripts/Runtime/Network/Bridges/NetworkEnemyBridge.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkEnemyBridge.cs)
    - [`Assets/Scripts/Runtime/Network/Bridges/NetworkStageSyncManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkStageSyncManager.cs)
    - [`Assets/Scripts/Runtime/Network/Bridges/NetworkLootManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkLootManager.cs)
    - [`Assets/Scripts/Runtime/Network/Bridges/NetworkBuildingSyncManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/Bridges/NetworkBuildingSyncManager.cs)
  - **Lobby & Menu UI (100% Pure `[SerializeField]` Inspector References)**:
    - [`Assets/Scripts/Runtime/Network/UI/MultiplayerLobbyUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/UI/MultiplayerLobbyUI.cs)
    - [`Assets/Scripts/Runtime/Network/UI/RoomThumbnailUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/UI/RoomThumbnailUI.cs)
    - [`Assets/Scripts/Runtime/Network/UI/RoomMemberSlotUI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/UI/RoomMemberSlotUI.cs)
    - [`Assets/Scripts/Runtime/Network/UI/PartyStatusHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Network/UI/PartyStatusHUD.cs)
    - [`Assets/Scripts/Runtime/UI/MainMenuManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/MainMenuManager.cs)
    - [`Assets/Scripts/Editor/MultiplayerDualClientLauncher.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/MultiplayerDualClientLauncher.cs)
- **รายละเอียดการพัฒนา**:
  1. **ระบบเมนูหลัก & ตั้งชื่อผู้เล่น (`MainMenu.unity` & `MainMenuManager.cs`)**:
     - แยกปุ่ม **`PLAY OFFLINE`** (`newGameBtn` — เลือกตัวละครเข้าเล่นคนเดียว) และปุ่ม **`ONLINE`** (`onlineBtn` — ย้ายไปซีน `Lobby_NetCode`)
     - ระบบตั้งชื่อผู้เล่นมุมขวาบน (`AccountName`, `ChangeNamePanel`, `ChangeNameButton`): เริ่มต้นสุ่มรหัส 7 ตัวอักษร (เช่น `9CS51XE`) หรือโหลดจาก `PlayerPrefs` (`TLE_PlayerAccountName`) เมื่อกดปุ่มเหลืองจะซ่อน `AccountName` แล้วเปิดตา `ChangeNamePanel` โดยใช้ชื่อปัจจุบันแสดงใน `Placeholder` และเมื่อกดยืนยันจะปิดตา `ChangeNamePanel` แล้วอัปเดตชื่อใหม่ไปใช้ทั้งใน Lobby และ Gameplay
  2. **ระบบค้นหาห้องและห้องเตรียมตัว 6 คน (`Lobby_NetCode.unity`)**:
     - ออกแบบสคริปต์ `MultiplayerLobbyUI`, `RoomThumbnailUI`, และ `RoomMemberSlotUI` ให้ผูกผ่านช่อง `[SerializeField]` ใน Inspector 100% (เปลี่ยนชื่อ GameObject ได้อิสระ)
     - **`SelectRoomPanel`**: ค้นหาห้องในวง LAN อัตโนมัติด้วย UDP Broadcast Beacon (Port `47777`) โดยใช้ชื่อหัวห้องเป็นชื่อห้อง หากยังไม่มีห้องใน LAN จะซ่อนแถวห้องทั้งหมด
     - **`RoomInfoPanel`**: รองรับผู้เล่น 1–6 คน เชื่อมกับ `CharacterDatabase.asset` (`ScriptableObject` ตัวเดียวครบทั้ง 7 อาชีพ) หากผู้เล่นเพิ่งเข้าห้องและยังไม่ได้เลือกตัวละครจะแสดงรูป Default (เข็มทิศ) ปุ่มสีเหลืองรูปประแจ (`selectCharacterButton`) แสดงเฉพาะช่องของตัวเราเองเพื่อเปิดหน้าเลือกตัวละคร ปุ่มสีแดง `[X]` (`kickButton`) แสดงเฉพาะหัวห้องเพื่อเตะลูกทีม และปุ่ม `ENTER WASTELAND` จำกัดให้หัวห้องกดเริ่มเกมได้คนเดียว
  3. **ระบบแยกเดินข้ามช่องพิกัด `(Stage X, Y)` แบบอิสระ & เจอกันเมื่ออยู่ช่องเดียวกัน**:
     - ผู้เล่นแต่ละคนเดินเข้าประตู `TransitionPortal` ข้ามช่องพิกัด `(X, Y)` บนแผนที่โลก 128x128 ได้อย่างอิสระโดยไม่ดึงเพื่อนทั้งตี้ตามไป
     - ซิงค์พิกัด `(stageX, stageY)` ของผู้เล่นแต่ละคนตลอดเวลา: หากผู้เล่นอยู่ในช่อง `(X, Y)` **เดียวกัน** จะเปิดแสดงตัวละคร เห็นกระสุน/การฟัน และสู้ซอมบี้ร่วมกันทันที แต่หากอยู่ **คนละช่อง** จะซ่อนตัวละครและกระสุนของอีกฝ่ายไว้จนกว่าจะเดินมาเจอกันในช่องเดียวกัน
     - แถบสถานะปาร์ตี้ `PartyStatusHUD` ด้านขวาของหน้าจอแสดงชื่อ อาชีพ หลอดเลือด สถานะล้มรอชุบ (Downed & Revive 30s) และพิกัดช่องปัจจุบัน `(X,Y)` ของสมาชิกแต่ละคนในทีม

---

## 22. ระบบ Cinematic Cutscene สำหรับอีเวนต์ `FleeingSurvivor` & Camera Whip-Pan
- **สคริปต์ & เอกสารที่เกี่ยวข้อง**:
  - [`RandomStageEventManager.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs) (`FleeingSurvivorCutsceneRoutine`)
  - [`FleeingSurvivorRunner.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Combat/FleeingSurvivorRunner.cs)
  - [`CameraFollow.cs`](file:///d:/TLEGIT/TheLastEmpire/Assets/Scripts/Runtime/Player/CameraFollow.cs) (`SetTemporaryTarget`, `ResetTarget`)
  - [`GDD/event-cutscene-design.md`](file:///d:/TLEGIT/TheLastEmpire/GDD/event-cutscene-design.md)
- **รายละเอียด**:
  - **ลำดับ Cutscene เปิดตัวเหตุการณ์:** ล็อกอินพุตผู้เล่นชั่วคราว โฟกัสกล้อง 1.0 วินาที -> ทำ **Camera Whip-Pan** (`smoothTime: 0.12f`) ข้ามห้องไปจับภาพ Maya ที่ฝั่งตรงข้าม -> แสดงกล่องบทพูดตะโกนเตือน (`"Help me!! They're right behind me!!"`) -> Maya เริ่มวิ่งหนีเข้าหาผู้เล่นและฝูงศัตรู 4–5 ตัวสปอว์นไล่หลังด้วยสปีดคัตซีน `1.0 m/s` -> ครบ 2.0 วินาทีเร่งสปีดศัตรูเป็น `3.5 m/s`, คืนกล้องกลับหาผู้เล่น, และปลดล็อกให้ต่อสู้ทันที
  - **แก้ไขระดับพื้นดิน (NPC & Enemy Grounding):** ปรับ `floorY` และ `naturalGroundY` จาก `CapsuleCollider` ให้เท้าของ NPC และศัตรูที่ไล่กวดสัมผัสพื้น `Y = 0` พอดี ไม่จมหรือลอย

---

## 12. แก้ไขบัคห้องว่างเปล่าจากการเปลี่ยนด่าน (Stage Transition Empty Void Bug Fix)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`TransitionPortal.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/TransitionPortal.cs)
  - [`EnvironmentManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/EnvironmentManager.cs)
  - [`PlayerController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/PlayerController.cs)
- **สาเหตุที่แท้จริง**:
  - ในซีน `Gameplay_3D.unity` มี Canvas UI เก่าชื่อ `CanvasColider` (จากเวอร์ชัน 2D เดิม) ที่มีคอมโพเนนต์ `TransitionPortal` ติดอยู่บน RectTransform (Layer 5: UI)
  - เมื่อคำสั่ง `FindObjectsByType<TransitionPortal>` ทำงานเพื่อค้นหาประตูทางเข้าของห้องใหม่ มันหยิบตัว Canvas UI Portal มาแทนที่จะเป็น 3D Portal จริงในฉาก ทำให้พิกัด Position ของตัวละครถูกวาร์ปไปที่ `(0.12, 0.50, 35.18)` ซึ่งอยู่ **นอกขอบเขตพื้นที่เล่นของห้อง (20 เมตรนอกแมพ)** ทำให้เห็นเป็นห้องว่างเปล่า ไม่มีสิ่งปลูกสร้างหรือศัตรู
- **การแก้ไข**:
  - เพิ่มฟังก์ชัน `IsWorldPortal(TransitionPortal portal)` ตรวจสอบและคัดกรอง RectTransform และ Layer 5 (UI) ออกทั้งหมด
  - กรองให้เลือกเฉพาะ 3D World Portal แท้ในฉาก ทำให้ผู้เล่นสปอว์นที่ประตูห้องใหม่อย่างถูกต้อง 100% เสมอ

---

## 13. ปรับปรุงระบบอีเวนต์หนีตาย Maya (Fleeing Survivor) & Animation วิ่ง
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`FleeingSurvivorRunner.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/FleeingSurvivorRunner.cs)
  - [`RandomStageEventManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs)
- **รายละเอียดการปรับปรุง**:
  - **Animation วิ่ง (Run Animation)**: แก้ปัญหาตัวละครค้างท่า Idle โดยใช้ `CrossFadeInFixedTime("Run", 0.05f)` ข้ามเงื่อนไข `HasExitTime` ใน Animator Controller พร้อมระบบดึง Animator Controller สำรองจาก `PlayerController.Instance` โดยตรง
  - **ปรับความเร็ว NPC**: ปรับลดความเร็วการวิ่งของ Maya ลง 1 m/s (จาก 5.0 m/s เหลือ **4.0 m/s**) ตามที่กำหนด
  - **ปิดการ Interact 100%**: ปิด `CanInteract = false` และสั่งทำลาย `NPCController` ทิ้งเมื่อเริ่มวิ่งหนีตาย เพื่อไม่ให้ขึ้นปุ่มกดคุยขวางหน้าจอ

---

## 14. ปิดการเกิดของเอเลี่ยนในเวลากลางวัน 100% (Strict Nighttime Alien Spawning)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`GameManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs)
  - [`RandomStageEventManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs)
- **รายละเอียด**:
  - ยกเลิกโอกาสการสุ่มเกิด 3% ของเอเลี่ยนในเวลากลางวันออกทั้งหมดใน `GameManager.cs`
  - กรอง `AlienCrawler` และ `AlienSpitter` ออกจากอีเวนต์สุ่มศัตรูช่วงกลางวัน (HostileAmbush และ FleeingSurvivor Chaser Pack) ทำให้เอเลี่ยนเกิดได้เฉพาะเวลากลางคืน (`DayNightManager.Instance.IsNight`) เท่านั้น

---

## 15. ป้องกัน Inspector คืนค่า Prefab เดิม (NPCDatabaseInitializer Overwrite Bug)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`NPCDatabaseInitializer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Editor/NPCDatabaseInitializer.cs)
- **สาเหตุ & การแก้ไข**:
  - เดิมมี `[InitializeOnLoad]` ที่รันทุกครั้งหลัง compile แล้วเขียนทับ `customModelPrefab` ใน `NPCDatabase` เป็น `.fbx` อัตโนมัติ
  - แก้ไขให้ตรวจสอบหาก ScriptableObject มีข้อมูลอยู่แล้วจะไม่เขียนทับ และให้ความสำคัญกับ `.prefab` ก่อนไฟล์ `.fbx` เสมอ ทำให้ค่าที่ตั้งไว้ใน Inspector ไม่ถูกรีเซ็ตกลับ

---

## 16. เพิ่มช่อง Reference บทพูดลอย & ไอคอนตัวละคร (Floating Dialog & NPCDataSO)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`NPCDataSO.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Data/NPCDataSO.cs)
  - [`NPCController.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/NPCController.cs)
  - [`FleeingSurvivorRunner.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/FleeingSurvivorRunner.cs)
- **รายละเอียด**:
  - เปิดช่อง Serialized Reference สำหรับ `dialogPanel`, `dialogText`, และ `dialogIcon` ใน Inspector
  - เพิ่มฟิลด์ `characterImage`, `npcIcon`, `npcPortrait` ใต้หมวดหมู่ `[Header("Portraits & Icons")]` ใน `NPCDataSO`
  - นำ `npcIcon` ไปแสดงผลแทนรูปกระเป๋าในกล่องข้อความลอยเหนือหัว (`DIalogPanel`) ทันทีเมื่อเกิด

---

## 17. ระบบ Obstacle Phasing สำหรับศัตรูที่วิ่งไล่กวด (Chaser Enemies Obstacle Phasing)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`BaseEnemyAI.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BaseEnemyAI.cs)
  - [`RandomStageEventManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs)
- **รายละเอียด**:
  - เพิ่มระบบ `EnableChaserPhasing(Transform targetPlayer, float restoreDistance = 4.5f)` และ `DisableChaserPhasing()`
  - ขณะเริ่มวิ่งไล่กวดมาจากฝั่งตรงข้าม Collider ทุกชิ้นของมอนสเตอร์จะถูกปรับเป็น `Trigger` ชั่วคราว และปิดแรงโน้มถ่วง พร้อมล็อคระดับความสูงแกน Y บนพื้น ทำให้วิ่งทะลุสิ่งกีดขวาง/ตึก/กำแพง/กล่อง และไม่ติดกันเอง
  - เมื่อเข้าใกล้ตัวผู้เล่นในระยะ `<= 4.5m` หรือเมื่อโดนโจมตี/ดาเมจ ระบบจะคืนค่า Collider กลับเป็น Solid Physical Collision และเปิด Gravity ปกติเพื่อเริ่มการต่อสู้ทันที
  - ปรับความเร็วไล่กวดของฝูงมอนสเตอร์เป็น **3.5 m/s** (ช้ากว่า Maya เล็กน้อย เพื่อให้วิ่งไล่กวดตามหลังอย่างเป็นธรรมชาติ)

---

## 18. สร้างโมเดล 3D ตัวละครใหม่ `Chibi_BlondeBrawler_Rigged` (รองรับ `Chibi_Player_Controller`)
- **ไฟล์ที่เกี่ยวข้อง**:
  - [`Tools/Create_Blonde_Brawler.py`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_Blonde_Brawler.py)
  - [`Assets/GeneratedModels/Chibi_BlondeBrawler_Rigged.fbx`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedModels/Chibi_BlondeBrawler_Rigged.fbx)
  - [`Assets/GeneratedModels/Chibi_BlondeBrawler_Source.blend`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedModels/Chibi_BlondeBrawler_Source.blend)
  - [`Assets/GeneratedModels/Chibi_BlondeBrawler_Preview.png`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/GeneratedModels/Chibi_BlondeBrawler_Preview.png)
- **รายละเอียด**:
  - สร้างโมเดล 3D Toy-Chibi ชายผมทองทรงตั้งแหลม คาดผ้าคาดหัวสีกรมท่า สวมแว่นกันแดดทรงเหลี่ยมสีดำพร้อมแถบแสงสะท้อน แปะพลาสเตอร์ยาที่แก้มขวา ยิ้มกว้างเห็นฟันขาว สวมเสื้อแจ็คเก็ตสีส้มคอตั้งขอบขาวทับเสื้อคอเต่าสีกรมท่า พร้อมสายรัดอกยุทธวิธี หัวเข็มขัดเงิน กระเป๋าอกคู่ ถุงมือชกเปิดนิ้วเสริมเกราะสนับมือสีส้ม กางเกงคาร์โก้สีกรมท่าสนับเข่า และรองเท้าบูท
  - ใช้โครงกระดูก `Chibi_Base_Rig` (18 Bones) และชุด Animation ครบทั้ง 11 ท่า (`Idle`, `Walk`, `Run`, `DashRoll`, `Slash1`, `Slash2`, `Slash3`, `GunHold`, `Shoot`, `Death`, `Sit`) ที่เข้ากันได้ 100% กับ `Chibi_Player_Controller` เหมือนโมเดล Chibi ชุดก่อนหน้า

---

## 19. ระบบ HUD เครื่องผลิตน้ำสะอาด (Water Purifier HUD & Capacity 3 Bottles)
- **สคริปต์ & พรีแฟบที่เกี่ยวข้อง**:
  - [`Assets/Scripts/Runtime/UI/WaterPurifierHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/WaterPurifierHUD.cs)
  - [`Assets/Scripts/Runtime/Building/WaterPurifierBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/WaterPurifierBuilding.cs)
  - [`Assets/Resources_Addressable/Prefabs/Environment/Craft/12_Water_Purifier_Station.prefab`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Resources_Addressable/Prefabs/Environment/Craft/12_Water_Purifier_Station.prefab)
  - [`Assets/Scenes/Gameplay_3D.unity`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scenes/Gameplay_3D.unity)
- **รายละเอียด**:
  - กำหนดความจุสูงสุดของเครื่องกลั่นน้ำเป็น **3 ขวดต่อเครื่อง** (`maxStoredWater = 3`) และเก็บสำรองในเครื่องเพื่อรอผู้เล่นมากดเก็บ
  - สร้างระบบหน้าต่าง `WaterPurifierHUD` ที่จะเปิดขึ้นมาเฉพาะเมื่อผู้เล่นเดินเข้าไปกด [E] Interact กับเครื่องผลิตน้ำ
  - ภายในหน้าต่างแบ่งแถวแสดงผล 3 ช่องตามสถานะจริง:
    - **เสร็จแล้ว (Produced)**: แสดงไอคอนขวดน้ำ, ชื่อ "Water Bottle" x1, และปุ่ม `[COLLECT]` ให้กดเก็บทีละขวดได้
    - **กำลังกลั่น (In Production)**: แสดงเปอร์เซ็นต์ % ความคืบหน้า และเวลานับถอยหลัง (เช่น `Purifying... (45%)` `33s`) พร้อมปุ่มสถานะ `[PURIFYING]` (ไม่สามารถกดได้)
    - **รอคิว (Waiting Queue)**: แสดงสถานะรอคิวผลิตขวดถัดไป
  - **ปุ่ม [Take all]**: รวบรวมน้ำสะอาดทั้งหมดที่ผลิตเสร็จแล้วในเครื่องเข้ากระเป๋าผู้เล่นทันทีในคลิกเดียว
  - **กล่อง Description Text**: แสดงรายละเอียดเครื่องจักร, ความจุถัง, อัตราการกลั่น, และสถานะพลังงานไฟฟ้า (40 ⚡)
  - รองรับการปิดหน้าต่างด้วยปุ่มสีแดง, กด [ESC], หรือเดินห่างออกจากตัวเครื่องเกินระยะตรวจจับ

---

## 20. แก้ไขระบบคราฟต์ไอเทม: บังคับกดค้างเท่านั้น (Strict Hold to Craft Fix)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`Assets/Scripts/Runtime/UI/CraftThumbnail.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/CraftThumbnail.cs)
- **สาเหตุ & การแก้ไข**:
  - เดิมใน `HandleCraftButtonClick()` มีการเรียก `ExecuteCraft()` โดยตรงเมื่อ Event `Button.onClick` ทำงาน ส่งผลให้การคลิกเพียงครั้งเดียว (Single Click) ลัดขั้นตอนและสั่งคราฟต์ไอเทมทันทีโดยไม่ต้องกดค้าง
  - แก้ไขให้การคลิกธรรมดาทำหน้าที่เพียงเลือกดูรายละเอียดแถวนั้น (`HandleRowSelectedClicked()`)
  - บังคับให้การคราฟต์จะเกิดขึ้นก็ต่อเมื่อผู้เล่น **กดคลิกค้าง (Hold)** บนปุ่มประแจจนหลอดกลม Radial Fill หมุนเต็ม 100% (ครบระยะเวลา `holdDuration = 1.0s`) เท่านั้น หากปล่อยมือก่อนหลอดจะค่อยๆ ลดกลับเป็น 0 และไม่เกิดการคราฟต์

---

## 21. ระบบโครงข่ายไฟฟ้าฐานและเชื่อมต่อเครื่องกรองน้ำ (Base Power Grid System & Water Purifier)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`Assets/Scripts/Runtime/Building/PowerGridManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/PowerGridManager.cs)
  - [`Assets/Scripts/Runtime/Building/GeneratorBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/GeneratorBuilding.cs)
  - [`Assets/Scripts/Runtime/Building/WaterPurifierBuilding.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Building/WaterPurifierBuilding.cs)
  - [`Assets/Scripts/Runtime/UI/WaterPurifierHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/WaterPurifierHUD.cs)
- **รายละเอียด**:
  - สร้าง `PowerGridManager` จัดการระบบไฟฟ้าในฐาน คำนวณความต้องการไฟ (Demand) เทียบกับกำลังการผลิต (Supply)
  - เครื่องปั่นไฟ `GeneratorBuilding` จ่ายไฟ 60W ต่อเครื่อง ในรัศมี 20 เมตร
  - เครื่องกลั่นน้ำ `WaterPurifierBuilding` ใช้ไฟ 40W (`powerDemand = 40.0f`):
    - **กรณีไม่มีเครื่องปั่นไฟในรัศมี**: ประสิทธิภาพพลังงาน = 0.0 (`PowerEfficiency = 0`) เครื่องจะหยุดนิ่งสนิท 0% ไม่เดินรอบการกลั่น และขึ้นสถานะ `[OFFLINE - NO POWER ⚡]`
    - **กรณีพลังงานไม่พอ (Brownout)**: ความเร็วในการกลั่นน้ำจะช้าลงตามอัตราส่วนไฟฟ้าจริง (Supply / Demand)
    - **กรณีพลังงานเพียงพอ**: เครื่องทำงานเต็มประสิทธิภาพ 100% ตามความเร็วรอบปกติ

---

## 10. ระบบเหตุการณ์ไดนามิก: Maya (Scout) วิ่งหนีตายข้ามฉากพร้อมฝูงมอนสเตอร์กวดตามหลัง (`FleeingSurvivor`)
- **สคริปต์ที่เกี่ยวข้อง**:
  - [`StageEventType.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/StageEventType.cs)
  - [`RandomStageEventManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs)
  - [`FleeingSurvivorRunner.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/FleeingSurvivorRunner.cs)
  - [`BossSpawnerRuntime.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/BossSpawnerRuntime.cs)
  - [`TransitionPortal.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/TransitionPortal.cs)
- **รายละเอียดการทำงานและฟังก์ชันหลัก**:
  1. **รูปแบบเหตุการณ์ (`FleeingSurvivor`)**:
     - เมื่อผู้เล่นก้าวเข้าสู่ห้อง Maya (Scout) จะปรากฏตัวขึ้นที่ประตูฝั่งตรงข้ามของห้อง และออกตัววิ่งหนีตายตัดผ่านห้องตรงดิ่งเข้าหาตัวผู้เล่น ผ่านหน้าผู้เล่น และวิ่งทะลุออกทางประตูที่ผู้เล่นเพิ่งก้าวเข้ามา
     - ลากฝูงศัตรูสายวิ่งกวด (ZombieRunner, AlienCrawler, ZombieDog, RobotKamikaze, AlienSpitter, ZombieNormal) จำนวน 4-5 ตัว ไล่ตามหลังเป็นแนวเส้นตรงบนถนนเส้นหลักเข้ามาหาผู้เล่น
  2. **สคริปต์ควบคุมการวิ่ง [`FleeingSurvivorRunner.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/FleeingSurvivorRunner.cs)**:
     - ดึงข้อมูลอัตลักษณ์ของ Maya (Scout) จาก `NPCDatabase` รหัส `watcher_maya` สวมทับบน Universal NPC Prefab ทันที
     - ความเร็วในการวิ่งปรับเป็น **1.5 m/s** (ฝูงมอนสเตอร์กวดตามที่ 1.35 m/s วิ่งตามหลังไม่แซงหน้า)
     - **ระบบวิ่งตรงเข้าหาตัว Player โดยตรง (Player Tracking)**: Maya ติดตามตำแหน่งของ `PlayerController` และวิ่งตรงเข้าหาตัวผู้เล่น เมื่อวิ่งเข้าใกล้ระยะประชิด 1.2 เมตรหรือผ่านตัวผู้เล่นไปแล้ว จึงมุ่งหน้าตรงออกสู่ประตูทางออกหลังผู้เล่นและหายตัวไป
     - มี Floating Speech Text แสดงเสียงตะโกนขอความช่วยเหลือแบบสุ่ม เช่น *"RUN FOR YOUR LIFE!!"*, *"THEY'RE RIGHT BEHIND ME!!"*, *"HELP! GET OUT OF THE WAY!!"*
     - **ป้องกันการติดตึก/สิ่งกีดขวาง 100%**: ปรับ `rb.isKinematic = true`, `rb.detectCollisions = false` และสั่งให้ Collider ทุกชิ้นในตัวและลูกๆ เป็น `isTrigger = true` รวมถึงล็อคระดับความสูงแกน Y บนพื้นห้อง ป้องกันปัญหาจมดินหรือสะดุดตึก
  3. **การคำนวณเวกเตอร์ตำแหน่งตรงกันข้ามกับตัวผู้เล่น (Opposite Spawn Point Calculation)**:
     - คำนวณจากตำแหน่งแกนหลักที่ผู้เล่นยืนอยู่จริงในห้อง:
       - **ผู้เล่นอยู่ซีกใต้ (South: `z < 0`):** Maya สปอว์นที่ฝั่งตรงข้ามด้านเหนือ (`z = +9.5f`) วิ่งลงใต้หาผู้เล่น และทะลุออกประตูด้านใต้ (`z = -18.0f`)
       - **ผู้เล่นอยู่ซีกเหนือ (North: `z >= 0`):** Maya สปอว์นที่ฝั่งตรงข้ามด้านใต้ (`z = -9.5f`) วิ่งขึ้นเหนือหาผู้เล่น และทะลุออกประตูด้านเหนือ (`z = +18.0f`)
       - **ผู้เล่นอยู่ซีกตะวันตก (West: `x < 0`):** Maya สปอว์นที่ฝั่งตรงข้ามด้านตะวันออก (`x = +15.5f`) วิ่งไปหาผู้เล่น และทะลุออกประตูตะวันตก (`x = -25.0f`)
       - **ผู้เล่นอยู่ซีกตะวันออก (East: `x >= 0`):** Maya สปอว์นที่ฝั่งตรงข้ามด้านตะวันตก (`x = -15.5f`) วิ่งไปหาผู้เล่น และทะลุออกประตูตะวันออก (`x = +25.0f`)
  4. **การแก้ไขข้อผิดพลาดเมื่อย้ายแมพไป-กลับ (Multi-Stage Persistence & Cleanup Fixes)**:
     - **เคลียร์สถานะข้ามห้อง (`CleanupActiveEvent`)**: เมื่อผู้เล่นวาร์ปเปลี่ยนห้อง ระบบจะหยุด Coroutine สปอว์นมอนสเตอร์ทันที และทำลาย NPC Maya ที่กำลังวิ่งอยู่ ไม่ให้หลุดไปค้างหรือสปอว์นมอนสเตอร์รั่วข้ามไปยังห้องถัดไป
     - **แก้ปัญหา Portal Phantom Trigger**: ตรวจสอบระยะห่างจริงของผู้เล่นก่อนเปิดใช้งาน Portal (`<= 3.5m`) และรีเซ็ต `_playerInRange = false` ทุกครั้งที่มีการวาร์ป ป้องกันประตูค้าง
     - **รอ 1 เฟรมเพื่อซิงค์ตำแหน่งสมบูรณ์**: หน่วงการประเมินอีเวนต์ในห้องใหม่ 1 เฟรม เพื่อให้ `TransitionPortal` วาร์ปตัวผู้เล่นไปอยู่ที่ประตูใหม่และอัปเดตฟิสิกส์ให้เสร็จเรียบร้อย 100% ก่อนคำนวณทิศทางการวิ่ง
     - **บันทึกศัตรูที่เหลือและเคลียร์ห้องอย่างถูกต้อง**: ฝูงศัตรูที่วิ่งตามหลัง Maya ถูกบันทึกลงใน `stage.remainingEnemyPrefabNames` หากผู้เล่นเดินกลับมาห้องเดิม มอนสเตอร์จะถูกฟื้นฟูกลับมาอย่างถูกต้อง และหากศัตรูหมดห้อง จะถูกบันทึกเป็น `isCleared = true` ทันที ไม่ติดบัคห้องค้างอีกต่อไป
  5. **การเชื่อมต่อ UI แจ้งเตือนกับพาเนลเกม (`Notification_HUD`)**:
     - ยกเลิกกล่อง Procedural ชั่วคราว และผสานเข้ากับพาเนล `Notification_HUD` ในฉากโดยตรง (`NamePanel/Name_text` และ `NotificationPanel/Notification_text`) พร้อมระบบ CanvasGroup Fade In/Out อย่างนุ่มนวล
  6. **เครื่องมือทดสอบและคีย์ลัด (Hotkeys & Cheat Menu)**:
     - เพิ่มแท็บ **"Events [F9]"** ใน `[+] Cheat Menu [F1]` บนหน้าจอ
     - **`Shift + F9`**: เสก Maya วิ่งหนีตายตัดผ่านห้องเข้าหาผู้เล่นทันทีในห้องปัจจุบัน
     - **`F9`**: จองคิวด่านถัดไป (Queue Event) เมื่อเดินข้ามประตูวาร์ป อีเวนต์จะทำงานแน่นอน 100%

---

## 11. การปรับสมดุลการเกิดของเอเลี่ยนช่วงกลางวันและกลางคืน (Day/Night Alien Spawn Rebalancing)
- **สคริปต์ที่เกี่ยวข้อง**: [`GameManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs)
- **รายละเอียดการปรับสมดุล**:
  1. แยกหมวดหมู่ศัตรูใน `configsToSpawn` ออกจากซอมบี้มาตรฐานอย่างชัดเจน โดยตรวจสอบ `AlienAI` หรือคำว่า `"Alien"` ในชื่อ Prefab
  2. **กลางคืน (Nighttime):** เอเลี่ยนยังคงเป็นภัยคุกคามหลัก โอกาสเกิด 80% ต่อชนิด สุ่มเกิด 0-3 ตัว
  3. **กลางวัน (Daytime):** ปรับลดโอกาสการเกิดเอเลี่ยนลงเหลือเพียง **3% (`0.03f`)** ทั่วทั้งห้อง และหากสุ่มเกิดสำเร็จ จะจำกัดจำนวนไว้ที่ **1 - 2 ตัวเสมอ** ป้องกันไม่ให้เอเลี่ยน (เช่น Shadow Lurker หรือ Skittering Crawler) เกิดเกลื่อนในเวลากลางวัน

---

## 5. ระบบสุ่มเหตุการณ์ฉุกเฉินประจำด่าน (Dynamic Random Stage Encounter System)
- **สคริปต์ [`StageEventType.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/StageEventType.cs) และ [`RandomStageEventManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/RandomStageEventManager.cs)**:
  - รองรับรูปแบบเหตุการณ์ฉุกเฉินที่สุ่มเจอได้ในห้องธรรมดาทั่วไป:
    1. **`SupplyAirdrop`**: แอร์ดรอปเสบียงทหารทิ้งร่มลงมากลางห้อง ตกอาวุธระดับสูง (Sniper, Katana, RPG, Shotgun), กระสุน Rifle Ammo (30-60 นัด), เงินสด (250-600 Gold), และชุดปฐมพยาบาล
    2. **`HostileAmbush`**: ฝูงศัตรูสายวิ่งเร็ว (ZombieRunner, RobotKamikaze, AlienCrawler, ZombieDog) 3-5 ตัว โผล่ล้อมกรอบผู้เล่นรอบทิศทางในระยะประชิดทันทีที่ก้าวผ่านประตู
    3. **`NomadTrader`**: พ่อค้าเร่พเนจร (Elena, Otto, Maya หรือ Roy) มาตั้งแคมป์ชั่วคราวในห้องธรรมดา ให้ซื้อขายไอเทมฉุกเฉิน
    4. **`RadioactiveFallout`**: หมอกกัมมันตรังสีสีเขียวปกคลุมห้อง ลดทัศนวิสัย และลด Sanity ของผู้เล่นทันที 10 หน่วย
    5. **`BloodMoonSurge`**: แสงห้องเปลี่ยนเป็นสีแดงสด ศัตรูในห้องได้รับบัฟเคลื่อนที่ไวขึ้น +30% (`ai.moveSpeed *= 1.30f`)
    6. **`ScavengerCache`**: เศษซากเสบียงลับ 4 จุดถูกซ่อนกระจายอยู่ตามมุมห้องให้เก็บฟรี
    7. **`FleeingSurvivor`**: ผู้รอดชีวิต (Maya) วิ่งหนีฝูงมอนสเตอร์ตัดผ่านห้องมาหาผู้เล่น
  - **Deterministic Persistence**: สุ่มจาก `stage.stageSeed + 4242` ทำให้ผลลัพธ์ของห้องเดิมไม่เปลี่ยนเมื่อเดินย้อนกลับมา
  - **การผสานระบบ**: เชื่อมเข้ากับ [`StageData.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/StageData.cs) และ [`GameManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Managers/GameManager.cs) ใน `SpawnLocalStageContent()` ครอบคลุมทั้งห้องใหม่, ห้องเคลียร์แล้ว, และห้องที่มี Template

---

## 6. สถาปัตยกรรม Single-Prefab สำหรับ NPC ด้วย Procedural SetData
- ยกเลิกการ Duplicate Prefab แยกรายตัวละคร ให้เหลือเพียง Universal Prefab ชิ้นเดียว
- ระบบกำหนดข้อมูล (SetData) จะส่งข้อมูลจาก ScriptableObject เพื่อโหลดโมเดล 3D Mesh, ข้อมูลร้านค้า, และบทสนทนาประจำตัวละครนั้นๆ ในจังหวะสปอว์น ช่วยลดการบำรุงรักษา Prefab ลงอย่างมหาศาล

---

## 7. โมเดลตัวละคร 3D Chibi NPC ชุดใหม่ 5 ตัวละคร (ใช้ Armature และ Rig เดียวกับตัวหลัก)
- สร้างโมเดล 3D Chibi NPC 5 ตัวละครด้วยสคริปต์ [Create_NPC_Characters.py](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Create_NPC_Characters.py) และ [Generate_NPC_Metas.py](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Tools/Generate_NPC_Metas.py) พร้อม Rigging โครงกระดูก 18 ชิ้น (`Chibi_Base_Rig`) ที่แชร์แอนิเมชันร่วมกับตัวละครหลักได้ทันที:
  1. **`Chibi_DoctorElena`**: แพทย์สนามหญิง เสื้อกาวน์สีขาว แว่นตากลม
  2. **`Chibi_MechanicOtto`**: ช่างซ่อมบำรุงชุดเอี๊ยมสีส้ม แว่นเชื่อมเหล็ก
  3. **`Chibi_WatcherMaya`**: พลสอดแนมหญิง ผ้าคลุมกันฝุ่นสีเขียว หมวกปีกกว้าง
  4. **`Chibi_SurvivorRoy`**: ผู้รอดชีวิตพเนจร เสื้อแจ็คเก็ตหนังและผ้าพันคอ
  5. **`Chibi_TraderViktor`**: พ่อค้าตลาดมืด หมวกเบเร่ต์สีดำ แว่นกันแดด และเสื้อโค้ตยาว

---

## 8. การปรับปรุงระบบเครื่องดื่มและการฟื้นฟูสถิติหลายค่า (Coffee & Tea Usability)
- เพิ่มและแก้ไขฟังก์ชันการดื่มกาแฟ (Coffee) และชา (Tea) ให้สามารถใช้งานได้โดยตรงจากช่องเก็บของ
- รองรับการฟื้นฟูสถิติพร้อมกัน 3 ค่า: ค่าน้ำ (Water), ความหิว (Hunger), และสติสัมปชัญญะ (Sanity)

---

## 9. การวางแผนสถาปัตยกรรมระบบเซฟ (8-Digit RoomCode & Persistence Architecture)
- จัดทำเอกสารข้อกำหนดเชิงเทคนิค [Docs/save-system-plan.md](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Docs/save-system-plan.md)
- ออกแบบโครงสร้างรหัสห้อง 8 หลัก (8-Digit RoomCode) เพื่ออำนวยความสะดวกในการแชร์และโหลดพิกัดห้องพร้อมสถานะของโลก

---

*(ประวัติการพัฒนาก่อนหน้า: 11 พฤศจิกายน 2026)*

## 1. ระบบ Log แจ้งเตือนไอเทมที่ได้รับและคราฟต์ (`Log_HUD` & Object Pool 10 ชิ้น)
- **สคริปต์ [`ItemLogHUD.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/ItemLogHUD.cs) และ [`LogThumbnail.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/UI/LogThumbnail.cs)**:
  - Pre-allocated Object Pool 10 ชิ้น แสดงผล 2 วินาที แจ้งเตือนทั้งการเก็บไอเทมและการคราฟต์/สร้าง

## 2. ระบบคราฟต์ไอเทม โต๊ะคราฟต์ และการซ่อนหมวดหมู่ (`Crafting & Workbench`)
- แยกเงื่อนไขโต๊ะคราฟต์ (`Survivor Workbench`) สำหรับหมวด `Building` และ `Defense` พร้อมซ่อนปุ่มหมวดหมู่เมื่อไม่ได้อยู่ใกล้โต๊ะคราฟต์

## 3. โมเดลตัวละคร 3D Rigged ใหม่ 3 ตัว (รองรับ `Chibi_Player_Controller`)
- สร้างโมเดล `Chibi_CurlyGirl_Rigged`, `Chibi_BlueOperative_Rigged`, และ `Chibi_HeavyStriker_Rigged`

## 4. ระบบเสาไฟ `Wooden Lantern Post` (`BUILD0023`) และระบบแยกสิ่งปลูกสร้างตามแมพ
- เสาไฟไม้เปิดไฟอัตโนมัติเวลากลางคืน และแยกระบบสิ่งปลูกสร้างตามพิกัดห้อง `(StageX, StageY)`
