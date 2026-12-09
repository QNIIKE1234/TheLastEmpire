# สรุปบันทึกการพัฒนาเกม (Work Summary) - 10 ธันวาคม 2026

เอกสารฉบับนี้สรุปงานพัฒนาและปรับแต่งกราฟิก/Performance ของโปรเจกต์ **The Last Empire** ประจำวันที่ 10 ธันวาคม 2026 บน Branch `main` (Commits `be9c78d4` → `05233121`)

---

## 1. อัปเกรดโมเดลสิ่งปลูกสร้าง พร็อพ เฟอร์นิเจอร์ และรถให้ขอบมน (Bevel + Weighted Normals)
* ปรับแก้ Generator Blender Python ใน `Tools/` และ export ทับไฟล์ `.fbx` เดิมทั้งหมด โดยคงชื่อ Mesh / Material / แกน Y-up เดิมไว้ครบเพื่อไม่ให้ Prefab หลุด:
  * **บ้าน & ร้านค้า** (`Create_Stylized_US_Houses.py` — 14 โมเดล)
  * **ตึกกลางเมือง** (`Create_Stylized_US_Midrises.py` — 7 โมเดล)
  * **แลนด์มาร์ก** (`Create_Stylized_US_Landmarks.py` — 17 โมเดล)
  * **พร็อพริมถนน & อนุสาวรีย์** (`Create_Stylized_US_Props.py` — 15 โมเดล)
  * **พร็อพ & ฉาก Apocalypse** (`Create_Apocalypse_Environment.py` — 28 โมเดล)
  * **เฟอร์นิเจอร์ & ของตกแต่ง** (`Create_LowPoly_Furniture_30.py` — 30 โมเดล `BUILD0024`–`BUILD0053`)
  * **รถ & มอเตอร์ไซค์** (`Create_Stylized_US_Vehicles.py` — 13 โมเดล) พร้อมเพิ่มล้อยางกลมเรียบและดีเทลรถเก่าพัง (กันชน/แร็คเอียง, ฝากระโปรงแง้ม, รอยร้าวกระจกหน้า, ไฟหน้าซ้ายแตก, กระจกมองข้างเหลือ 1 ข้าง)
* ตรวจสอบและคืนชุด `Assets/GeneratedBaseItems/` กลับจาก `354c5e92` หลังจากพบว่า `Create_Survivor_Base_Assets.py` เป็นเวอร์ชันเก่า (Z-up และ Material slot ไม่ตรงกับ Prefab ปัจจุบัน) แก้ปัญหา `14_Sanity_Beacon_Lantern` และสิ่งปลูกสร้างคราฟต์พลิกนอน/สีชมพู

## 2. Item Drop ทรงลูกบาศก์มนกลม & แก้ Material ชมพู `Building_StorageCrate.prefab`
* สร้าง `Tools/Create_ItemDrop_RoundedCube.py` → `Assets/GeneratedModels/ItemDrop_RoundedCube.obj` (`432 tris`, ขนาด `1×1×1`, Superellipsoid `p = 3.8`, Smooth Analytic Normals, UV 6 ด้านตั้งตรงไม่กลับด้าน) พร้อม `.meta` GUID คงที่ `d4f8a2c19e3b4705b81e6f2a9c40d712`
* ผูกเข้ากับ `Assets/Resources_Addressable/Prefabs/Item/ItemPrefabs.prefab` (ตรวจสอบ `NetworkLootManager.cs` แล้วซิงค์ Host & Client ตรงกันทุกเครื่อง)
* แก้ `Assets/Resources_Addressable/Prefabs/Building/Building_StorageCrate.prefab` จาก Cube เปล่าที่ Material เป็น `{fileID: 0}` (สีชมพู) ไปใช้ลังไม้ `11_Wooden_Storage_Crate.fbx` พร้อม Material ครบ 10 ช่อง

## 3. แก้บั๊ก Shader `WeatheredWorldLit` & สุ่มรถมอม 30% / ปกติ 70% (Co-op Synced)
* แก้บั๊กบรรทัดแรกของ `Assets/Shaders/WeatheredWorldLit.shader` (ลบอักษรไทย `ทร` หน้าคำสั่ง `Shader`) ทำให้ระบบ World-Space Weathering กลับมาคอมไพล์และทำงานได้ทั้งเกม
* เพิ่ม `_DamageStrength` ใน `WeatheredWorldLit.shader` สำหรับคราบเขม่า, สีถลอกเห็นเหล็ก/สนิม และรอยขูดขีด
* เพิ่ม `IsDeterministicWornVehicle(stageSeed, worldPos)` และ `WeatheringProfile.VehicleClean` ใน `RuinEnvironmentDresser.cs`:
  * **30%** ของรถจะได้โปรไฟล์มอมเต็มรูปแบบ (`WeatheringProfile.Vehicle`: สนิม, โคลนล้อ, คราบฝน, ฝุ่นหลังคา, เขม่า, รอยถลอก)
  * **70%** ของรถดูสะอาดปกติ (`WeatheringProfile.VehicleClean`: ไม่มีสนิม/คราบ แต่ยังรับฝนเปียกและหิมะบนหลังคาได้)
  * ซิงค์ตรงกัน 100% ระหว่าง Host & Client จาก `stage.stageSeed` + พิกัดจอด (0 Network packets) และคืน Material เดิมก่อนสุ่มทุกครั้งเพื่อรองรับรถที่ถูก Pool ข้ามด่าน

## 4. Performance Optimization (GPU / Polygon / GC)
* **GPU (`WeatheredWorldLit.shader`)**: แทนที่ `sin()` ด้วย pure-ALU `WeatherHash` และลด Noise taps จาก `15 → 4 taps/pixel` (~8× เร็วขึ้น)
* **Polygon Count**: ปรับ Bevel เป็น 2 segments (1 segment สำหรับชิ้นย่อย) + Weighted Normals ลดโพลีกอนลง 44–64%:
  * `Stylized_Apoc_Building_01_Residential_Ruin.fbx`: `20,376 → 8,936 tris`
  * `Stylized_House_Suburban_B.fbx`: `12,344 → 5,048 tris`
  * `Stylized_Vehicle_Police_SUV.fbx`: `9,352 → 5,208 tris`
  * `Stylized_Vehicle_FireTruck.fbx`: `11,692 → 6,428 tris`
  * `ItemDrop_RoundedCube.obj`: `1,200 → 432 tris`
* **CPU / GC (`RuinEnvironmentDresser.cs`)**: ใช้ `List<Renderer>` กลางแบบ reuse (`GetComponentsInChildren(true, s_TempRenderers)`) ลด GC Allocation ตอนโหลด/เปลี่ยนด่าน
