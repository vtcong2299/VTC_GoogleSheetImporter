# Changelog

## [1.12.0] - 2027-01-02

### Added
- Tab Cai dat co o **Repo key** va nut **Lay key tu dong**: lay `credential.json` tu repo git private ve
  `%APPDATA%/VTCSheetImporter/` bang dang nhap git co san cua may, khong luu mat khau. Link repo chi luu trong EditorPrefs.
- Da co key thi nut doi thanh **Cap nhat key** de lay lai khi doi key.
- **Tai sheet** khi chua co key ma da co link repo thi tu lay key mot lan; loi thi tai kieu khong can key.

## [1.11.0] - 2027-01-02

### Added
- Tai sheet **khong can key**: sheet de **Anyone with the link: Viewer** duoc tai bang file `.xlsx` Google xuat ra, du tab, dung
  ten va thu tu, ngay gio giu dang chu. Chua co key thi hien **Che do chi doc, khong can key** thay cho canh bao.
- Co key nhung Google tra loi 403/404 thi tool tu thu cach khong can key truoc khi bao loi.
- Canh bao trong Console cac o so co the bi Google lam tron con 6 chu so (tu 10^15 tro len) khi tai khong dung key.
- Key dung chung cho moi project tren may: `%APPDATA%/VTCSheetImporter/credential.json`, nut **Chep key vao may nay** trong tab
  Cai dat. Thu tu tim: sau UserSettings cua project, truoc package Naba.

### Changed
- Sheet rieng tu, sai ID, mat mang: bao ro bang tieng Viet kem cach sua.
- **Ghi de len Google**, **Tao tab**, **Xoa tab tren Google** van can key; khong co key thi bao ngay khi bam.
- Khong co key thi khong tu hoi Google khi chon sheet (phai tai ca file), bam **Kiem tra Google** khi can.
- Chep key vao noi da co key thi hoi truoc khi ghi de.

## [1.10.1] - 2026-12-30

### Changed
- Nut **Xoa tab tren Google** chuyen xuong goc duoi ben trai, xa cac nut Script / Asset / Tim de tranh bam nham.

## [1.10.0] - 2026-12-30

### Added
- Nut **Xoa tab tren Google** o dau tab da co tren Google: go lai dung ten tab de xac nhan, tool sao luu gia tri cac o
  thanh `.tsv` trong `Library/SheetBackup` roi xoa tab tren sheet that. Tab trong tool giu lai, chuyen thanh tab chua co
  tren Google.

## [1.9.0] - 2026-12-28

### Added
- Tim trong bang giong Google Sheet: **Ctrl+F** (hoac nut **Tim**) o tab **Du lieu**. O khop to xanh, co so thu tu / tong so,
  Enter toi o sau, Shift+Enter ve o truoc, Esc dong. Tim ca dong ten class va header, khong phan biet hoa thuong.

## [1.8.6] - 2026-12-23

### Added
- Tab **Du lieu** cua tab co asset cu: o khac asset co vien vang va hien gia tri trong asset (gach ngang) → gia tri moi;
  dong moi nen xanh. Dong tab con ghi so o doi, dong moi, dong da xoa. Dong duoc ghep theo cot dau tien nen chen hoac
  xoa dong o giua khong lam cac dong khac bi to nham.

### Fixed
- Chi doi cot ghi chu hoac dong `#` khong con bi bao asset cu, vi tool so noi dung that khi du lieu tab doi.

## [1.8.5] - 2026-12-22

### Changed
- Mau trang thai tab: **chua co asset** mau tim, **asset cu, can sinh lai** mau vang.

### Fixed
- Dong chu duoi ten tab qua dai day cot chi tiet rong hon cua so, che nut **Tai sheet**, **Script**, **Asset** va cac nut
  o chan. Chu dai gio bi cat bot, re chuot xem du.
- Kiem tra asset cu so ca object asset dang JSON nen co the bao cu sai vi thong tin phu cua Unity. Gio so tung dong, tung
  field, va ghi ro cho khac dau tien: dong, field, gia tri trong asset va trong tool.

## [1.8.4] - 2026-12-22

### Added
- Trang thai tab **asset cu, can sinh lai** (cham cam): asset khong con khop du lieu trong tool, vi du sau **Tai sheet**
  co du lieu moi, sau khi sua o trong tool, hoac file asset bi sua ngoai tool. Nut **Asset** sang mau chinh khi asset cu
  hoac chua co.
- Moi lan Generate Asset luu dau cua tab (ma bam du lieu va thoi diem ghi file asset) vao SheetSource de so nhanh. Asset
  chua co dau (sinh tu ban cu hoac Naba) hoac file asset doi ngoai tool thi tool dung thu trong bo nho va so noi dung that
  mot lan.

## [1.8.3] - 2026-12-22

### Changed
- Enum trung ten khong con bao loi header neu tool chon duoc: uu tien enum co ten day du dung bang chu tren header (vi
  du `EnemyType` la enum khong namespace, khong phai `SuperHeroEvolution.EnemyType`), van trung thi chon enum cung
  assembly voi script sinh ra. Header giu nguyen, khong can them `@Assembly`, Naba van doc duoc.
- Chi tu chon khi enum do doc duoc het gia tri trong cot va khong enum trung ten nao doc duoc nhieu hon; neu khong, van
  bao loi va mo khung **Sua** de chon.
- Tab **Cot**: cot tu chon enum co nhan **tu chon**, bam de xem moi enum trung ten, enum duoc chon va so gia tri khop.
  Dong duoi ten tab ghi so cot enum tool da tu chon.

### Fixed
- Enum khong namespace trung ten ngan voi enum co namespace (vi du `EnemyType` va `SuperHeroEvolution.EnemyType`) khong
  ghi duoc tren header nao, khung **Sua** khong co lua chon cho no.

## [1.8.2] - 2026-12-22

### Changed
- Khung **Sua** o tab **Cot**: lua chon gon hon (ten enum hoac kieu, assembly ghi nho), hien 3 lua chon dau, con lai sau
  **Xem them**. Header day du chi nam trong o sua ben duoi.
- Moi lua chon ghi so gia tri trong cot doc duoc, vi du `6/6`. Lua chon doc duoc het va hon han lua chon sau duoc danh
  dau **★ khuyen dung** va chon san; cung doc duoc het thi kieu chat hon duoc khuyen dung (int truoc float, string).
  Khong chac thi khong danh dau.
- Dong ket qua bao so gia tri doc duoc va canh bao khi chi doc duoc mot phan.

## [1.8.1] - 2026-12-22

### Added
- Tab **Cot**: cot loi header co nut **Sua**, mo khung sua ngay duoi dong loi: chon **Cach sua** trong cac goi y hoac
  **Tu go header**, sua o header, xem ngay ket qua doc lai (kieu C# hoac loi), roi **Ap dung vao tab**.
- Goi y: enum trung ten thi liet ke tung enum kem namespace va assembly, uu tien enum cung assembly voi script sinh ra;
  enum khong tim thay thi goi y enum ten gan giong; kieu go sai thi goi y tien to gan nhat; thieu kieu, ten field la hoac
  trung thi goi y ten hop le. Moi goi y deu doc lai duoc bang importer.
- Header enum nhan them `@Assembly` de chon enum khi trung ca ten day du, vi du `s_Rarity:RarityType@Assembly-CSharp`.
- Tab **Du lieu**: sua duoc o A1 va dong header cua moi tab, ke ca tab da co tren Google.
- Ap dung thi o header duoc sua trong tool (to vang). Tab da co tren Google thi bam **Ghi de len Google** de luu len sheet
  that.

## [1.8.0] - 2026-12-21

### Added
- Nut **+ Them tab** o cuoi cot Tabs: tao tab moi ngay trong tool, sua o A1, header va du lieu tren luoi, roi bam **Tao
  tab nay tren Google**.
- Tab chua co tren Google co thanh sua rieng: doi ten tab, them/xoa dong, them/xoa cot (chon kieu hoac enum), xoa tab.
- Nut **Kiem tra Google** tren thanh sheet: hoi lai Google, bao tab nao chua co tren Google va tab nao chua co trong tool.
- Dong duoi ten tab ghi ro **da co** / **chua co tren Google** va gio kiem tra gan nhat.

### Changed
- O sua trong tab chua co tren Google luu thang, khong tinh vao **N o da sua** vi chua co gia tri goc tren Google.
- Tai sheet giu dung tab dang chon theo ten.

### Removed
- **Sheet Builder**: menu `VTC > Sheet Builder`, nut **+ Tao sheet** va viec doan kieu tu danh sach field. Dung **+ Them
  tab** thay the.

### Fixed
- Tab bi xoa tren Google van bi coi la da co nen khong hien nut **Tao tab nay tren Google**. Tool gio hoi lai Google mot
  lan cho moi sheet khi chon sheet sau luc mo cua so, khong chi dua vao danh sach da luu.
- **Tai sheet** xoa mat tab chi co trong tool. Gio hoi giu lai hay bo.

## [1.7.1] - 2026-12-18

### Added
- Tab chi co trong tool (them vao SheetSource bang code, chua co tren Google) hien mau cam kem dau `+` tren cot Tabs.
  Tool so voi danh sach tab tren Google lay luc Tai sheet, hoac doc metadata khi chon sheet lan dau.
- Nut **Tao tab nay tren Google** khi dang chon tab nhu vay: hoi xac nhan (ten tab, so cot, so dong), tao tab bang
  `CreateTab` voi dinh dang va dropdown enum nhu Sheet Builder, bo cac o sua cua tab do roi Tai lai sheet. Google tu
  choi neu trung ten nen tab cu khong bi ghi de.

### Changed
- **Ghi de len Google** gap o sua thuoc tab chua co tren Google thi hoi: tao tab do truoc, huy, hoac bo qua tab do va ghi
  cac tab con lai (o sua cua tab bo qua van giu trong tool).
- Tab tao tu tool ghi moi o dang chu (`stringValue`) de sheet locale vi_VN khong doi `15.5` thanh ngay. Sheet Builder
  van ghi so va bool dung kieu nhu truoc.
- Tab moi co so dong it nhat bang so dong dang co cong 100 (truoc co dinh 1000).

## [1.7.0] - 2026-12-16

### Added
- Sua o ngay trong tab Du lieu: bam dup hoac Enter de sua, Enter luu, Esc huy. O da sua to vang, re chuot xem gia tri
  goc. Generate Asset dung luon du lieu da sua.
- Thanh **N o da sua** o cuoi cua so: **Huy sua** tra ve gia tri luc tai, **Ghi de len Google** ghi len sheet that. Truoc
  khi ghi, tool doc lai Google, bao o nao nguoi khac da doi sau luc tai, va sao luu cac tab vao `Library/SheetBackup`.

### Changed
- Kiem tra enum: **Sua sheet thanh** chi sua trong bang sua cua tool, khong ghi thang len Google nua.
- Tai sheet khi con o da sua chua ghi thi hoi truoc khi bo.

## [1.6.0] - 2026-12-16

### Added
- Nut **Kiem tra enum** tren thanh sheet va tab con **Kiem tra**: liet ke gia tri o cot enum khong co trong code, moi gia
  tri chon sua o tren Google Sheet thanh ten enum co san (goi y ten gan nhat), them ten moi vao khai bao enum trong file
  `.cs`, hoac bo qua.

## [1.5.1] - 2026-12-16

### Fixed
- Dai bieu tuong cot Sheets khi cua so hep rong 66px (truoc 44px), hien 4 ky tu dau ten sheet.
- Cac o thu muc (Script, Asset, Sprite, Prefab, Asset khac) nhan keo tha folder tu tab Project; keo file thi lay thu muc chua no.

## [1.5.0] - 2026-12-16

### Changed
- Mau nhan tim: thanh cong cu chuyen mau, cac cot nen anh tim, nut chinh to dac, dong dang chon co vach tim ben trai.
- Trang Cau hinh: moi nhom co mau va vach rieng (Google Sheet xanh la, Thu muc xanh duong, Tim asset vang, O trong xam).
- Nut **Generate All Script** / **Generate All Asset** chuyen xuong thanh day cot chi tiet, luon thay du cua so hep.
- Cua so hep hon 900px: cot Sheets thu thanh dai bieu tuong 44px, cot Tabs hep lai, email credential rut gon.
  Kich thuoc toi thieu cua cua so giam con 640x420.

## [1.4.0] - 2026-12-14

### Changed
- Giao dien dap noi: nut bo goc, noi len khoi nen, bam hoac dang bat thi chim xuong; o nhap, o tim kiem va dong dang
  chon dap chim; the noi dung va nhan trang thai bo goc. Nen sinh bang code cho ca giao dien toi, sang va man hinh 2x.

## [1.3.0] - 2026-12-14

### Added
- Trang **Tao sheet** (`VTC > Sheet Builder` hoac nut tren thanh cong cu): nhap ten sheet, o A1 va danh sach field
  viet tu do (`int Id`, `Name string`, `List<int> Costs`, `n_Id`, hoac chi ten field), tool dung header, dong mau va
  xem truoc. Hang them nhanh chon duoc moi kieu, ke ca enum (chon trong project hoac go ten). Loi va canh bao kiem tra bang chinh bo doc header cua importer.
- **Tao tren Google Sheet**: them tab moi vao spreadsheet, co dong header, dropdown cho enum va bool, ghi chu kieu tren
  header, cot danh sach va vector dat dang van ban. Khong ghi de tab dang co. Can share quyen Editor cho service account.
- **Copy de dan**: copy noi dung de dan vao o A1 khi chi co quyen Viewer.

## [1.2.0] - 2026-12-11

### Changed
- Bo cuc ba cot: Sheets | Tabs | Chi tiet, khong con phai cuon trang dai.
- Chi tiet tab chia tab con Du lieu / Cot / Cau hinh; mot mau nhan, nut chinh doi theo viec can lam
  tiep (Script khi chua co class, Asset khi da co).
- Cot Tabs co cham mau trang thai, so dong du lieu, chu thich mau, phim len/xuong de doi tab,
  menu chuot phai (Generate, hien script, hien asset, copy ten class).

### Added
- Tab Du lieu xem duoc toan bo sheet: chi ve dong dang hien, co dinh dong 1-2 va cot so dong,
  do rong cot theo noi dung, header loi to do.

## [1.1.0] - 2026-12-11

### Changed
- Giao dien moi: thanh tren hien trang thai credential, danh sach sheet co tim kiem va menu chuot phai
  (hien asset, mo sheet, nhan ban, xoa), khoi cau hinh gap duoc.
- Bang cac tab voi trang thai tung tab: bo qua, thieu thong tin, loi header, chua co script,
  script cu can sinh lai, chua co asset, da sinh. Nut Script / Asset tren tung dong.
- Bang du lieu co luoi, ten cot A B C, dong ghi chu in nghieng.
- Trang Huong dan co o tim kieu, bam mot dong de copy header mau.

## [1.0.0] - 2026-12-11

### Added
- Cua so `VTC > Sheet Importer` (Alt+Shift+G): danh sach sheet, trang Huong dan, trang Cai dat.
- Tai toan bo tab cua Google Sheet bang service account, khong can DLL Google hay Odin.
- Kieu don: int, long, uint, ulong, short, ushort, byte, sbyte, float, double, bool, string, char,
  Vector2/3/4, Vector2Int/3Int, Quaternion, Color, Rect, Sprite, Texture2D, GameObject, AudioClip,
  Material, SkeletonDataAsset, SkeletonAnimation.
- `li.<kieu>` (List), `ar.<kieu>` (mang), enum `s_Ten:Enum` / `e_Ten:Enum`, enum Flags `A|B`,
  cap `p<k,v>` sinh `SheetPair<K,V>`.
- Nut Generate All Script va Generate All Asset cho moi tab cua sheet.
- Bao loi theo o (vd `o C7`), tab loi khong ghi de asset cu.
- Nhap cau hinh SheetInfo cua tool Naba.
