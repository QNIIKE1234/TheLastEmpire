# The Last Empire - Guidebook Master Reference (Item & Loot Guide)

เอกสารฉบับนี้เป็นข้อมูลอ้างอิงฉบับสมบูรณ์สำหรับใช้จัดทำ **Guidebook ในเกม** ครอบคลุมไอเทมทั้งหมด **103 ชิ้นหลัก + Weapon Artifacts 234+ ชิ้น** พร้อมจุดดรอปเฉพาะจุด (Contextual Loot Tables) แหล่งซื้อจากร้านค้า NPC, การคราฟต์, การปลูกพืช และการล่ามอนสเตอร์/บอส

> **สถานะการตรวจสอบไอเทมทั้งหมด (Audit Status)**:
> ตรวจสอบแล้ว **ไอเทมใช้งานจริงทุกชิ้น (102/102 ชิ้น + Weapon Artifacts ทุกชิ้น) สามารถหาได้จริงในเกม 100%**
> - แก้ไขจุดโหว่เดิมที่วัตถุดิบคราฟต์ **14 ชิ้น** (`Rough Stone`, `Plant Fiber`, `Sturdy Rope`, `Charcoal Lump`, `Clean Glass Bottle`, `Nostalgic Cassette Tape`, `Scrap Leather`, `Copper Wire Spool`, `Industrial Glue`, `Rubber Strips`, `Sulfur Powder`, `Spring Steel Coil`, `Hardened Resin`, `Ceramic Shard`) ไม่มีจุดดรอป โดยกระจายลงภาชนะที่สมจริงแล้ว
> - เพิ่ม `Gas Canister` (เชื้อเพลิงปืนพ่นไฟ) ลงร้านค้า NPC, รถดับเพลิง, ถังน้ำมัน และตู้เครื่องมือคลังสินค้าแล้ว
> - หมายเหตุ: `ITEM0004_Money` (`Cash`) คือระบบเงินในกระเป๋า และ `ITEM0005_ETC` (`ETC`) เป็น Placeholder เก่าที่ไม่ได้ใช้ในสูตรคราฟต์หรือเกมเพลย์

---

## 1. ตารางสรุปจุดหาของตามประเภทภาชนะ (Context-Specific Loot)

ระบบสุ่มของใน [`LootContainer.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Player/LootContainer.cs) และ [`BuildingInteriorManager.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Map/BuildingInteriorManager.cs) แยกประเภทของที่ดรอปตามความสมจริงของภาชนะและเฟอร์นิเจอร์:

| ประเภทภาชนะ / เฟอร์นิเจอร์ | ตำแหน่งที่พบ | ของที่ดรอปได้ (Thematic Loot) | ของที่ **ไม่ดรอป** |
| :--- | :--- | :--- | :--- |
| **รถพลเรือน** (`Sedan`, `Van`, `Truck`, `Bus`, `Taxi`, `Bike`, `Scooter`) | ริมถนน / ลานจอดรถ | `Torn Copper Wiring`, `Copper Wire Spool`, `Scrap Metal Plate`, `Rubber Strips`, `Spring Steel Coil`, `Hydraulic Piston Bolt`, `Synthetic Machine Oil`, `Refined Fuel Can`, `Duct Tape`, `Scrap Leather`, `Basic Logic Chip`, `Nostalgic Cassette Tape`, `Water Bottle` | ยา/ชุดปฐมพยาบาล |
| **รถตำรวจ** (`Police SUV`, `Police Sedan`, `Police Motorcycle`) | ริมถนน / ด่านตรวจ | `Ammo` (กล่องสุ่ม), `Torn Copper Wiring`, `Scrap Metal Plate`, `Duct Tape`, `Bandage`, `Signal Flare`, `UV Flashbang`, `Spring Steel Coil`, `Tactical Flashlight` (หายาก), `Pistol` / `Shotgun` (หายาก) | อาหารสด |
| **รถดับเพลิง** (`Fire Truck`) | ริมถนน | `Water Bottle`, `Scrap Steel Pipe`, `Sturdy Rope`, `Rubber Strips`, `Refined Fuel Can`, `Gas Canister`, `First Aid Kit`, `Bandage`, `Fire Axe` (หายาก) | - |
| **ถังขยะ / ถังน้ำมันสนิม** (`Trash Bin`, `Rusty Drum Stack`, `Barrel Cluster`) | ข้างถนน / ในอาคาร | `Scrap Metal Plate`, `Clean Glass Bottle`, `Plant Fiber`, `Rubber Strips`, `Ceramic Shard`, `Charcoal Lump`, `Duct Tape`, `Industrial Glue`, `Hardened Resin`, `Sulfur Powder`, `Box of Nails`, `Refined Fuel Can`, `Gas Canister` | **ไม่ดรอปยา/อาวุธ** |
| **กองซากปูน / แบริเออร์ / ป้ายรถเมล์** (`Rubble Pile`, `Concrete Barricade`, `Wooden Barricade`, `Ruined Bus Stop`) | ริมถนน / ซากเมือง | `Rough Stone`, `Wood Log`, `Ceramic Shard`, `Plant Fiber`, `Scrap Steel Pipe`, `Box of Nails`, `Sturdy Rope`, `Charcoal Lump`, `Scrap Metal Plate`, `Hardened Resin` | **ไม่ดรอปยา/อาหาร** |
| **กระสอบทราย / จุดทหาร** (`Sandbag Pile`, `Weapon Rack`) | แนวป้องกัน / ในอาคาร | `Ammo`, `Gunpowder Mix`, `Sulfur Powder`, `Scrap Metal Plate`, `Spring Steel Coil`, `Grenade`, `Signal Flare`, `UV Flashbang`, `Reinforced Titanium Plate`, `Bandage` (กระสอบทราย), อาวุธ (ชั้นวางปืน) | อาหาร |
| **ตู้เหล็ก / กล่องเครื่องมือ / ชั้นเหล็ก / ลังสินค้า** (`Metal Supply Cabinet`, `Tool Chest`, `Workbench`, `Steel Rack`, `Cargo Crate`, `Supply Crate`) | โกดัง / ในอาคาร | `Scrap Metal Plate`, `Copper Wire Spool`, `Torn Copper Wiring`, `Scrap Steel Pipe`, `Box of Nails`, `Spring Steel Coil`, `Industrial Glue`, `Duct Tape`, `Hardened Resin`, `Rubber Strips`, `Refined Fuel Can`, `Gas Canister`, `Basic Logic Chip` | **ไม่ดรอปยา/อาหาร** |
| **ตู้ยา / กล่องเวชภัณฑ์** (`Medical Cabinet`, `Medical Supply Box`) | คลินิก / ห้องพยาบาล | `Bandage`, `First Aid Kit`, `Potion`, `Adrenaline Shot`, `Anti-Panic Sedatives`, `Clean Water Filter` | เศษเหล็ก/ขยะ |
| **ตู้เย็น / ตู้แช่ / เคาน์เตอร์ครัว** (`Refrigerator`, `Beverage Cooler`, `Kitchen Cabinet`, `Kitchen Counter`) | บ้าน / ร้านสะดวกซื้อ | `Canned Food`, `Water Bottle`, `Bread`, `Energy Bar`, `Hot Black Coffee`, `Herbal Calming Tea`, `Clean Glass Bottle`, `Clean Water Filter` | เศษเหล็ก/อาวุธ |
| **ตู้เสื้อผ้า / หีบปลายเตียง** (`Wooden Wardrobe`, `Footlocker`, `Dresser`) | บ้านพักอาศัย | `Scrap Leather`, `Sturdy Rope`, `Torn Infected Cloth`, `Duct Tape`, `Nostalgic Cassette Tape`, `Pack of Cigarettes`, `Ammo` | - |
| **โต๊ะทำงาน / ชั้นหนังสือ / เคาน์เตอร์ร้าน** (`Desk`, `Bookshelf`, `Reception Desk`, `Checkout Counter`, `Display Shelf`) | บ้าน / ออฟฟิศ / ร้านค้า | `Nostalgic Cassette Tape`, `Industrial Glue`, `Duct Tape`, `Basic Logic Chip`, `Hot Black Coffee`, `Herbal Calming Tea`, `Pack of Cigarettes` (ร้านค้ามีอาหาร/น้ำ/ขนม) | - |

---

## 2. อาวุธปืน อาวุธประชิด และกระสุน (Weapons & Ammo)

### อาวุธปืน (Ranged Weapons — 9 ชิ้น)
| รหัส | ชื่อไอเทม | แหล่งที่หาได้ |
| :--- | :--- | :--- |
| `ITEM0006` | **Pistol** | ร้านค้า NPC, รถตำรวจ (หายาก), ชั้นวางปืน / บ้านร้าง, คราฟต์, อาวุธเริ่มต้น (`Phantom`) |
| `ITEM0024` | **Revolver** | ร้านค้า NPC, ชั้นวางปืน / บ้านร้าง, คราฟต์, อาวุธเริ่มต้น (`Marksman`) |
| `ITEM0022` | **SMG** | ร้านค้า NPC, ชั้นวางปืน / โกดัง, คราฟต์ |
| `ITEM0007` | **Shotgun** | ร้านค้า NPC, รถตำรวจ (หายาก), ชั้นวางปืน / โกดัง, คราฟต์, อาวุธเริ่มต้น (`Juggernaut`) |
| `ITEM0008` | **Rifle** | ร้านค้า NPC, บอส `ZombieLeader`, คราฟต์, อาวุธเริ่มต้น (`Vanguard`) |
| `ITEM0023` | **Sniper Rifle** | ร้านค้า NPC, คราฟต์, Random Stage Event, อาวุธเริ่มต้น (`Marksman`) |
| `ITEM0027` | **Crossbow** | ร้านค้า NPC, คราฟต์, อาวุธเริ่มต้น (`Scavenger`) |
| `ITEM0025` | **Flamethrower** | ร้านค้า NPC, คราฟต์ |
| `ITEM0026` | **Rocket Launcher** | ร้านค้า NPC, คราฟต์, Random Stage Event |

### อาวุธประชิด (Melee Weapons — 9 ชิ้น)
| รหัส | ชื่อไอเทม | แหล่งที่หาได้ |
| :--- | :--- | :--- |
| `ITEM0012` | **Knife** | ร้านค้า NPC, ชั้นวางปืน / บ้านร้าง, คราฟต์, อาวุธเริ่มต้น (`Vanguard`) |
| `ITEM0013` | **Baseball Bat** | ร้านค้า NPC, ชั้นวางปืน / บ้านร้าง, คราฟต์ |
| `ITEM0014` | **Machete** | ร้านค้า NPC, ชั้นวางปืน / โกดัง, คราฟต์ |
| `ITEM0016` | **Fire Axe** | ร้านค้า NPC, รถดับเพลิง, ชั้นวางปืน / โกดัง, คราฟต์ |
| `ITEM0017` | **Katana** | ร้านค้า NPC, คราฟต์, Random Stage Event, อาวุธเริ่มต้น (`Phantom`) |
| `ITEM0018` | **Sledgehammer** | ร้านค้า NPC, โกดัง, คราฟต์, อาวุธเริ่มต้น (`Juggernaut`) |
| `ITEM0019` | **Survival Spear** | ร้านค้า NPC, คราฟต์, อาวุธเริ่มต้น (`Scavenger`) |
| `ITEM0020` | **Stun Baton** | ร้านค้า NPC, คราฟต์ |
| `ITEM0021` | **Chainsaw** | ร้านค้า NPC, คราฟต์ |

### กระสุน (Ammunition — 7 ชิ้น)
| รหัส | ชื่อไอเทม | แหล่งที่หาได้ |
| :--- | :--- | :--- |
| `ITEM0002` | **Ammo** (กล่องสุ่มกระสุน) | ดรอปจากมอนสเตอร์ทุกฝ่าย, รถตำรวจ, กระสอบทราย, ชั้นวางปืน, ตู้เสื้อผ้า (เก็บเข้าตัวจะสุ่มเปิดเป็นกระสุนจริง 30% ของแม็ก) |
| `ITEM0009` | **Pistol Ammo** | ร้านค้า NPC, คราฟต์, เปิดกล่อง `Ammo` |
| `ITEM0010` | **Shotgun Ammo** | ร้านค้า NPC, คราฟต์, เปิดกล่อง `Ammo` |
| `ITEM0011` | **Rifle Ammo** | ร้านค้า NPC, คราฟต์, เปิดกล่อง `Ammo` |
| `ITEM0028` | **Heavy Ammo** | ร้านค้า NPC, คราฟต์ |
| `ITEM0029` | **Bolts** | ร้านค้า NPC, คราฟต์ |
| `ITEM0103` | **Gas Canister** | ร้านค้า NPC (`45G`), รถดับเพลิง, ถังน้ำมันสนิม, ตู้เครื่องมือ/โกดัง |

---

## 3. อุปกรณ์ต่อสู้กลางคืน ยุทธวิธี และอัปเกรด (Night Combat & Tactical)

| รหัส | ชื่อไอเทม | แหล่งที่หาได้ |
| :--- | :--- | :--- |
| `ITEM0015` | **Grenade** | ร้านค้า NPC, กระสอบทราย, ชั้นวางปืน, โกดัง, คราฟต์ |
| `ITEM0098` | **Tactical Flashlight** | ร้านค้า NPC (`120G`), รถตำรวจ (หายาก) |
| `ITEM0099` | **Night Vision Goggles** | ร้านค้า NPC (`380G`) |
| `ITEM0100` | **Signal Flare** | ร้านค้า NPC (`95G`), รถตำรวจ, กระสอบทราย, ชั้นวางปืน |
| `ITEM0101` | **Thermal Bio-Visor** | ร้านค้า NPC (`420G`) |
| `ITEM0102` | **UV Flashbang** | ร้านค้า NPC (`140G`), รถตำรวจ, กระสอบทราย |
| `ITEM0097` | **Backpack Expansion** | ร้านค้า NPC (`ShopUI` — ขยายช่องกระเป๋า) |

---

## 4. ยา อาหาร น้ำดื่ม ค่าสติ และผลผลิตจากแปลงปลูก (Consumables & Farming)

### ยาและเวชภัณฑ์ (Medical — 5 ชิ้น)
| รหัส | ชื่อไอเทม | แหล่งที่หาได้ |
| :--- | :--- | :--- |
| `ITEM0033` | **Bandage** | ตู้ยา / คลินิก, รถตำรวจ, รถดับเพลิง, กระสอบทราย, ร้านค้า NPC, คราฟต์ |
| `ITEM0034` | **First Aid Kit** | ตู้ยา / คลินิก, รถดับเพลิง, ร้านค้า NPC, คราฟต์ |
| `ITEM0001` | **Potion** | ตู้ยา / คลินิก, มอนสเตอร์ทุกฝ่าย, ร้านค้า NPC, คราฟต์ |
| `ITEM0035` | **Adrenaline Shot** | ตู้ยา / คลินิก, ร้านค้า NPC, คราฟต์ |
| `ITEM0078` | **Anti-Panic Sedatives** | ตู้ยา / คลินิก, คราฟต์ |

### อาหาร น้ำดื่ม และฟื้นฟูสติ (Food, Drink & Sanity — 10 ชิ้น)
| รหัส | ชื่อไอเทม | แหล่งที่หาได้ |
| :--- | :--- | :--- |
| `ITEM0003` | **Bread** | ตู้เย็น / ครัว / ร้านสะดวกซื้อ, ซอมบี้, ร้านค้า NPC |
| `ITEM0030` | **Canned Food** | ตู้เย็น / ครัว / ร้านสะดวกซื้อ, ร้านค้า NPC |
| `ITEM0031` | **Cooked Meat** | ร้านค้า NPC, ทำอาหารที่กองไฟ / คราฟต์ |
| `ITEM0032` | **Energy Bar** | ตู้เย็น / ครัว / ร้านสะดวกซื้อ, ซอมบี้แทงก์/พ่นพิษ/บอส, ร้านค้า NPC |
| `ITEM0091` | **Water Bottle** | ตู้เย็น / ครัว / ร้านสะดวกซื้อ, รถพลเรือน, รถดับเพลิง, เครื่องกรองน้ำ (`WaterPurifier`), ร้านค้า NPC (`20G`) |
| `ITEM0090` | **Clean Water Filter** | ตู้ยา / คลินิก, ตู้เย็น / ครัว, คราฟต์ |
| `ITEM0076` | **Hot Black Coffee** | ตู้เย็น / ครัว / ร้านสะดวกซื้อ, โต๊ะทำงาน / ชั้นหนังสือ, คราฟต์ |
| `ITEM0079` | **Herbal Calming Tea** | ตู้เย็น / ครัว / บ้านพัก, โต๊ะทำงาน / ชั้นหนังสือ, คราฟต์ |
| `ITEM0077` | **Pack of Cigarettes** | ร้านสะดวกซื้อ, ตู้เสื้อผ้า, โต๊ะทำงาน / ชั้นหนังสือ |
| `ITEM0080` | **Nostalgic Cassette Tape** | โต๊ะทำงาน / ชั้นหนังสือ, ตู้เสื้อผ้า, รถพลเรือน (วิทยุรถ) |

### พืชผลจากการปลูก (Farming Planters — 5 ชิ้น)
> คราฟต์กล่องปลูกพืช (`Planter Box`) วางที่ฐานแล้วกด **`[E]`** เพื่อเก็บเกี่ยวได้เรื่อยๆ (โตไวขึ้น +35% ในฤดูฝน/ตอนฝนตก)

| รหัส | ชื่อไอเทม | แปลงปลูกที่ใช้ |
| :--- | :--- | :--- |
| `ITEM0092` | **Fresh Lime** | `Lime Planter Box` (`CRAFT0087`) |
| `ITEM0093` | **Potato** | `Potato Planter Box` (`CRAFT0088`) |
| `ITEM0094` | **Ripe Tomato** | `Tomato Planter Box` (`CRAFT0089`) |
| `ITEM0095` | **Sweet Carrot** | `Carrot Planter Box` (`CRAFT0090`) |
| `ITEM0096` | **Strawberry** | `Strawberry Planter Box` (`CRAFT0091`) |

---

## 5. วัตถุดิบคราฟต์และก่อสร้าง (Crafting & Building Materials — 18 ชิ้น)

| รหัส | ชื่อไอเทม | จุดฟาร์มหลักที่หาได้ |
| :--- | :--- | :--- |
| `ITEM0066` | **Wood Log** | กองซากปูน / แบริเออร์ / ป้ายรถเมล์, บ้านร้าง |
| `ITEM0067` | **Rough Stone** | กองซากปูน (`Rubble Pile`), แบริเออร์คอนกรีต, ป้ายรถเมล์ |
| `ITEM0068` | **Plant Fiber** | กองซากปูน / แบริเออร์ / ป้ายรถเมล์, ถังขยะ / ถังน้ำมัน |
| `ITEM0069` | **Sturdy Rope** | รถดับเพลิง, ตู้เสื้อผ้า / หีบปลายเตียง, กองซากปูน / แบริเออร์ |
| `ITEM0070` | **Box of Nails** | ตู้เหล็ก / กล่องเครื่องมือ / ชั้นเหล็ก / ลังสินค้า, กองซากปูน / แบริเออร์, ถังขยะ |
| `ITEM0071` | **Duct Tape** | ตู้เหล็ก / กล่องเครื่องมือ, รถพลเรือน / รถตำรวจ, ถังขยะ, ตู้เสื้อผ้า, โต๊ะทำงาน, ร้านสะดวกซื้อ |
| `ITEM0072` | **Scrap Steel Pipe** | ตู้เหล็ก / กล่องเครื่องมือ / โกดัง, รถดับเพลิง, กองซากปูน / แบริเออร์ |
| `ITEM0073` | **Charcoal Lump** | ถังขยะ / ถังน้ำมัน, กองซากปูน / แบริเออร์ |
| `ITEM0074` | **Gunpowder Mix** | กระสอบทราย, ชั้นวางปืน, โกดัง, คราฟต์ (ใช้ `Charcoal Lump` + `Sulfur Powder`) |
| `ITEM0075` | **Clean Glass Bottle** | ถังขยะ / ถังน้ำมัน, ตู้เย็น / ครัว / ร้านสะดวกซื้อ |
| `ITEM0081` | **Scrap Leather** | ตู้เสื้อผ้า / หีบปลายเตียง, รถพลเรือน (เบาะรถ) |
| `ITEM0082` | **Copper Wire Spool** | รถพลเรือน, ตู้เหล็ก / กล่องเครื่องมือ / โกดัง |
| `ITEM0083` | **Industrial Glue** | ตู้เหล็ก / กล่องเครื่องมือ, ถังขยะ, โต๊ะทำงาน / ชั้นหนังสือ |
| `ITEM0084` | **Rubber Strips** | รถพลเรือน, รถดับเพลิง, ตู้เหล็ก / กล่องเครื่องมือ, ถังขยะ |
| `ITEM0085` | **Sulfur Powder** | กระสอบทราย, ถังขยะ / ถังน้ำมัน |
| `ITEM0086` | **Refined Fuel Can** | รถพลเรือน, รถดับเพลิง, ถังน้ำมันสนิม, ตู้เครื่องมือ / โกดัง |
| `ITEM0087` | **Spring Steel Coil** | รถพลเรือน, รถตำรวจ, กระสอบทราย, ตู้เหล็ก / กล่องเครื่องมือ |
| `ITEM0088` | **Hardened Resin** | ตู้เหล็ก / กล่องเครื่องมือ, ถังขยะ / ถังน้ำมัน, กองซากปูน / แบริเออร์ |
| `ITEM0089` | **Ceramic Shard** | กองซากปูน / แบริเออร์, ถังขยะ |

---

## 6. ชิ้นส่วนมอนสเตอร์ 3 ฝ่าย & บอส (Faction & Boss Drops — 30 ชิ้น)

### ฝ่าย Zombie (`ZombieNormal`, `Runner`, `Dog`, `Boomer`, `Spitter`, `Tank`, บอส `ZombieLeader`)
| รหัส | ชื่อไอเทม | แหล่งดรอป |
| :--- | :--- | :--- |
| `ITEM0036` | **Contaminated Flesh** | ซอมบี้ทุกชนิด |
| `ITEM0037` | **Torn Infected Cloth** | ซอมบี้ทุกชนิด, ตู้เสื้อผ้า |
| `ITEM0038` | **Rotten Bone Claw** | ซอมบี้ทุกชนิด |
| `ITEM0039` | **Decayed Infected Fang** | ซอมบี้ทุกชนิด |
| `ITEM0040` | **Tainted Ichor Vial** | ซอมบี้ทุกชนิด |
| `ITEM0041` | **Concentrated Virus Strain** | ซอมบี้ทุกชนิด |
| `ITEM0042` | **Hardened Spine Segment** | ซอมบี้ทุกชนิด |
| `ITEM0043` | **Toxic Bile Sac** | ซอมบี้ทุกชนิด |
| `ITEM0044` | **Pulsing Abomination Heart** | **เฉพาะบอส `ZombieLeader`** |
| `ITEM0045` | **Titan Skull Crest** | **เฉพาะบอส `ZombieLeader`** |

### ฝ่าย Robot (`RobotNormal`, `Blade`, `Drone`, `Gunner`, `Kamikaze`, `Laser`, `Tanker`, บอส `RobotLeader`)
| รหัส | ชื่อไอเทม | แหล่งดรอป |
| :--- | :--- | :--- |
| `ITEM0046` | **Scrap Metal Plate** | หุ่นยนต์ทุกชนิด, รถพลเรือน / รถตำรวจ, ตู้เหล็ก / โกดัง, ถังขยะ / กองซากปูน |
| `ITEM0047` | **Torn Copper Wiring** | หุ่นยนต์ทุกชนิด, รถพลเรือน / รถตำรวจ, ตู้เหล็ก / โกดัง |
| `ITEM0048` | **Hydraulic Piston Bolt** | หุ่นยนต์ทุกชนิด, รถพลเรือน |
| `ITEM0049` | **Basic Logic Chip** | หุ่นยนต์ทุกชนิด, รถพลเรือน, ตู้เหล็ก / โต๊ะทำงาน |
| `ITEM0050` | **Synthetic Machine Oil** | หุ่นยนต์ทุกชนิด, รถพลเรือน |
| `ITEM0051` | **High-Capacity Capacitor** | หุ่นยนต์ทุกชนิด |
| `ITEM0052` | **Reinforced Titanium Plate** | หุ่นยนต์ทุกชนิด, กระสอบทราย, โกดัง |
| `ITEM0053` | **Advanced Neural Processor** | หุ่นยนต์ทุกชนิด |
| `ITEM0054` | **Miniature Fusion Reactor** | **เฉพาะบอส `RobotLeader`** |
| `ITEM0055` | **Military Overdrive Servo** | **เฉพาะบอส `RobotLeader`** |

### ฝ่าย Alien (`AlienNormal`, `Crawler`, `Hook`, `Invisible`, `Smart`, `Spitter`, บอส `AlienLeader`)
| รหัส | ชื่อไอเทม | แหล่งดรอป |
| :--- | :--- | :--- |
| `ITEM0056` | **Chitin Carapace Shard** | เอเลี่ยนทุกชนิด |
| `ITEM0057` | **Phosphorescent Acid Blood** | เอเลี่ยนทุกชนิด |
| `ITEM0058` | **Xeno Nerve Tendril** | เอเลี่ยนทุกชนิด |
| `ITEM0059` | **Cracked Alien Spore Husk** | เอเลี่ยนทุกชนิด |
| `ITEM0060` | **Prismatic Stinger** | เอเลี่ยนทุกชนิด |
| `ITEM0061` | **Bio-Plasma Sac** | เอเลี่ยนทุกชนิด |
| `ITEM0062` | **Chameleon Phase Membrane** | เอเลี่ยนทุกชนิด |
| `ITEM0063` | **Psionic Resonator Gland** | เอเลี่ยนทุกชนิด |
| `ITEM0064` | **Overlord Xenocrystal Core** | **เฉพาะบอส `AlienLeader`** |
| `ITEM0065` | **Gravitational Bio-Organ** | **เฉพาะบอส `AlienLeader`** |

---

## 7. Weapon Artifacts (234+ ชิ้น)

อาวุธทุกชิ้นในเกม (18 อาวุธ + Universal Artifacts) มี Weapon Artifacts เฉพาะตัวสำหรับติดตั้งอัปเกรดความสามารถ โดยมีอัตราการดรอปใน [`LootDropper.cs`](file:///d:/Unity%20Game%20Project/Eruption/TheLastEmpire/TheLastEmpire/Assets/Scripts/Runtime/Combat/LootDropper.cs):
* **มอนสเตอร์ทั่วไป**: โอกาสดรอป **5%** (แบ่งเป็น Common 80% / Rare 20%)
* **บอสประจำฝ่าย (`ZombieLeader`, `RobotLeader`, `AlienLeader`)**: โอกาสดรอป **50%** (แบ่งเป็น Common 50% / Rare 30% / **Legendary 20%**)
