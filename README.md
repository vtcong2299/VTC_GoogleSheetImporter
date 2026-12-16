# VTC Sheet Importer

Doc Google Sheet thanh class C# va ScriptableObject. Moi tab la mot bang du lieu: o A1 la ten class,
dong 2 la header `kieu_TenField`, tu dong 3 la du lieu.

Tuong thich dinh dang sheet cua Naba Googlesheet Importer (`n_`, `s_`, `f_`, `li.n_`, `s_Ten:Enum`),
class sinh ra cung ten va cung field danh sach (`WeaponData.weapons`), asset cung ten `Raw<Tab>.asset`.

## Phu thuoc

Khong phu thuoc package nao. Chi dung Unity va .NET co san (HttpClient, RSA). Odin va Spine la tuy chon:
co Odin thi danh sach sinh ra co `[TableList]`, co Spine thi dung duoc kieu `skeDat_` / `spine_`.

## Cai dat

Package Manager > Add package from disk / git URL. Mo `VTC > Sheet Importer`.

### Credential

Tool doc sheet bang service account. File `.json` chua private key nen KHONG dat trong package hay
commit len git. Tool tim file theo thu tu:

1. Duong dan rieng cua may (tab Cai dat > Chon file .json), luu trong EditorPrefs.
2. `UserSettings/VTCSheetImporter/credential.json` cua project (thu muc UserSettings khong len git).
3. File trong package Naba neu project con cai package do.

Share sheet cho email service account (hien trong tab Cai dat) voi quyen Viewer.

## Quy trinh

1. `+ Them sheet`, dan link sheet, chon Script Folder va Asset Folder.
2. `Tai sheet`.
3. `Generate All Script`, cho Unity bien dich.
4. `Generate All Asset`.

Chi doi so lieu: Tai sheet + Generate All Asset. Them hoac doi cot: chay lai ca hai.

## Sua o trong tool

Tab **Du lieu**: bam dup (hoac chon o roi Enter/F2) de sua, Enter luu, Esc huy. O da sua to vang, re chuot thay gia tri
luc tai. Cac o sua nam trong bang sua cua sheet (luu trong asset SheetSource), Generate Asset dung luon du lieu da sua.

Thanh **N o da sua** o cuoi cua so cho chon:

- Khong ghi: giu sua trong tool, sheet that khong doi. Lan Tai sheet sau se hoi truoc khi bo cac o nay.
- **Huy sua**: tra moi o ve gia tri luc tai.
- **Ghi de len Google**: doc lai cac tab tren Google, bao o nao da bi nguoi khac doi sau luc tai, sao luu cac tab do
  thanh `.tsv` trong `Library/SheetBackup`, roi ghi cac o da sua. Can share quyen **Editor** cho service account; loi
  thi cac o sua van giu trong tool.

Chi sua duoc o du lieu (tu dong 3), khong sua dong A1 va header.

## Kiem tra enum

Nut **Kiem tra enum** tren thanh sheet quet moi tab, tim gia tri o cot enum khong co trong enum cua project (so khong
phan biet hoa thuong, gia tri so luon hop le). Tab con **Kiem tra** liet ke tung gia tri sai kem vi tri o, moi gia tri
chon mot cach:

- **Sua sheet thanh**: doi o sang mot ten enum co san, tool goi y ten gan nhat. O duoc sua trong bang sua cua tool
  (xem muc tren), muon doi sheet that thi bam **Ghi de len Google**.
- **Them vao enum**: chen ten moi vao cuoi khai bao enum trong file `.cs` (Assets hoac package nhung/local), giu thut le
  va dau phay; enum co gia tri gan tay hoac `[Flags]` thi ghi them gia tri ke tiep. Gia tri co dau cach hoac ky tu la
  duoc doi thanh ten C# hop le va sua ca o cho khop.
- **Bo qua**.

Bam **Ap dung**. Them enum xong cho Unity bien dich roi bam Asset. Cot dropdown tren Google khong tu them ten enum moi.

## Tao sheet moi

`VTC > Sheet Builder` (hoac nut `+ Tao sheet` trong cua so Sheet Importer):

1. Nhap **Ten sheet** (ten tab) va **O A1** (ten class).
2. Liet ke field, moi dong mot field. Viet kieu nao cung duoc:

   | Dong | Header sinh ra |
   |---|---|
   | `int Id` / `Id int` / `Id: int` / `n_Id` | `n_Id` |
   | `List<int> Costs` / `int[] Levels` | `li.n_Costs` / `ar.n_Levels` |
   | `WeaponKind Kind` (enum) | `s_Kind:WeaponKind` |
   | `Pair<int,string> Reward` | `p<n,s>_Reward` |
   | `float Damage = 12.5 // sat thuong` | `f_Damage`, gia tri mau 12.5, ghi chu tren header |
   | `MaxHp` (chi ten) | doan kieu theo ten, hien mau vang de kiem tra lai |

   Hang duoi cung de them nhanh: chon Don/List/Mang, kieu, ten roi **+ Field**. Chon kieu **enum** (cuoi danh sach) thi
   hien them o ten enum: go tay hoac bam **Chon...** de lay enum trong project.

3. Xem truoc o luoi ben duoi, sua het dong do.
4. **Tao tren Google Sheet** (can share quyen **Editor** cho service account) hoac **Copy de dan** vao o A1 cua tab trong.
   Dan tay thi dat cac cot danh sach, vector thanh Format > Number > Plain text truoc, neu khong Google co the doi `1,2`
   thanh so.

Tool chi them tab moi, khong sua tab dang co. Enum chua co trong project van tao duoc sheet, nhung phai them enum
truoc khi Generate Script. Cot asset (Sprite, Prefab...) de trong o dong mau.

## Ky hieu header

| Header | Kieu C# | Vi du o |
|---|---|---|
| `n_` `int_` | int | `12` |
| `l_` `long_` | long | `9000000000` |
| `u_` `ul_` `sh_` `ush_` `by_` `sb_` | uint, ulong, short, ushort, byte, sbyte | `5` |
| `f_` `float_` | float | `1.5` |
| `d_` `double_` | double | `0.125` |
| `b_` `bool_` | bool | `true`, `1`, `yes`, `x` |
| `s_` `string_` | string | `Kiem go` |
| `c_` `char_` | char | `A` |
| `v2_` `v3_` `v4_` `v2i_` `v3i_` | Vector2/3/4, Vector2Int/3Int | `1,2,3` |
| `q_` | Quaternion (Euler) | `0,90,0` |
| `col_` | Color | `#FF8800`, `red`, `255,128,0` |
| `rect_` | Rect | `0,0,100,50` |
| `sp_` `tex_` `pref_` `au_` `mat_` | Sprite, Texture2D, GameObject, AudioClip, Material | ten asset |
| `skeDat_` `spine_` | SkeletonDataAsset, SkeletonAnimation (can Spine) | ten asset |
| `li.<kieu>_` | List<T> | `1,2,3` hoac `a;b;c` |
| `ar.<kieu>_` | T[] | `1,2,3` |
| `s_Ten:Enum` `e_Ten:Enum` | enum co san | `Sword`, Flags `Fire|Ice` |
| `p<n,s>_` | SheetPair<int,string> | `5:Gold` |
| `li.p<s,n>_` | List<SheetPair<string,int>> | `Gold:100,Gem:5` |

- Danh sach tach bang `,`; neu o co `;` thi tach bang `;` (dung cho vector, mau, chuoi co dau phay).
- So thuc dung dau cham, khong phu thuoc ngon ngu may.
- Cot header trong hoac bat dau `#`: cot ghi chu, bo qua. Dong co o dau bat dau `#` va dong trong: bo qua.
- Tab ten bat dau `#` hoac `_`: khong sinh.
- O trong: lay gia tri dong tren (tuy chon "O trong lay dong tren", mac dinh bat) hoac gia tri mac dinh.
- `decimal` khong co vi Unity khong serialize kieu nay.

Bang day du co trong tab Huong dan cua cua so.
