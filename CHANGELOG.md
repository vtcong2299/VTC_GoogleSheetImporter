# Changelog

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
