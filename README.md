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

### Doc sheet khong can key

Google Sheet > Share > General access > **Anyone with the link**, quyen **Viewer**. Dan link vao tool roi bam **Tai sheet**, khong can
cai dat gi them. Ai co link deu xem duoc sheet, du lieu can giu kin thi dung key.

- Tool tai file `.xlsx` Google xuat ra. Ngay gio lay dung dinh dang cua o; dinh dang ngay mac dinh va ten thang / thu theo kieu My,
  muon chac chan thi dat dinh dang ngay cu the cho cot.
- Google chi ghi toi da 15 chu so co nghia; so tu 10^15 tro len (16 chu so) con bi lam tron con 6 chu so trong file
  `.xlsx`; tool canh bao cac o co the bi trong Console. Can du chu so thi dung key hoac dat o dang van ban.
- Ghi de, tao tab, xoa tab tren Google va doc sheet rieng tu van can key.

### Key service account (khong bat buoc)

Co key thi tool doc bang Google Sheets API; API tra loi 403/404 thi tu thu cach khong can key. File `.json` chua private key nen
KHONG dat trong package hay commit len git. Tool tim file theo thu tu:

1. Duong dan rieng cua may (tab Cai dat > Chon file .json), luu trong EditorPrefs.
2. `UserSettings/VTCSheetImporter/credential.json` cua project (thu muc UserSettings khong len git).
3. `%APPDATA%/VTCSheetImporter/credential.json`, dung chung cho moi project tren may (tab Cai dat > **Chep key vao may nay**).
4. File trong package Naba neu project con cai package do.

#### Lay key tu repo git

Repo git **private** co file `credential.json` o thu muc goc. Tab Cai dat: dan link vao o **Repo key**, bam **Lay key tu dong**. Tool clone
vao thu muc tam, kiem tra file, chep vao `%APPDATA%/VTCSheetImporter/` roi xoa thu muc tam.

- May can cai git va da dang nhap tai khoan co quyen vao repo. Tool khong hoi va khong luu mat khau; link co kem token bi tu choi.
- Chua co key ma da co link repo thi **Tai sheet** tu lay key mot lan moi lan mo Unity; loi thi tai kieu khong can key.
- Da co key thi tool khong tu ghi de, doi key thi bam **Cap nhat key**.

Share sheet cho email service account (hien trong tab Cai dat) voi quyen Viewer, muon ghi len Google thi quyen Editor.

## Quy trinh

1. `+ Them sheet`, dan link sheet, chon Script Folder va Asset Folder.
2. `Tai sheet`.
3. `Generate All Script`, cho Unity bien dich.
4. `Generate All Asset`.

Chi doi so lieu: Tai sheet + Generate All Asset. Them hoac doi cot: chay lai ca hai.

Tab co cham vang **asset cu, can sinh lai** khi asset khong con khop du lieu trong tool (sau Tai sheet, sau khi sua o,
hoac file asset bi sua ngoai tool); bam **Asset** de sinh lai.
Trong tab **Du lieu**, o khac asset co vien vang va hien `gia tri trong asset → gia tri moi`, dong moi nen xanh.

## Tim trong bang

Tab **Du lieu**: bam **Ctrl+F** hoac nut **Tim**, go chu can tim. Moi o khop to xanh, bang tu cuon toi o khop dau tien tinh tu
o dang chon. Enter / ▼ toi o sau, Shift+Enter / ▲ ve o truoc, het thi vong lai, Esc dong. Chi tim trong tab dang mo, ca dong
ten class va header, khong phan biet hoa thuong.

## Sua o trong tool

Tab **Du lieu**: bam dup (hoac chon o roi Enter/F2) de sua, Enter luu, Esc huy. O da sua to vang, re chuot thay gia tri
luc tai. Cac o sua nam trong bang sua cua sheet (luu trong asset SheetSource), Generate Asset dung luon du lieu da sua.

Thanh **N o da sua** o cuoi cua so cho chon:

- Khong ghi: giu sua trong tool, sheet that khong doi. Lan Tai sheet sau se hoi truoc khi bo cac o nay.
- **Huy sua**: tra moi o ve gia tri luc tai.
- **Ghi de len Google**: doc lai cac tab tren Google, bao o nao da bi nguoi khac doi sau luc tai, sao luu cac tab do
  thanh `.tsv` trong `Library/SheetBackup`, roi ghi cac o da sua. Can share quyen **Editor** cho service account; loi
  thi cac o sua van giu trong tool.

Moi o deu sua duoc, ke ca o A1 va header; o sua cua tab da co tren Google cho **Ghi de len Google**.

## Tab chua co tren Google

Tab chi co trong tool hien mau cam kem dau `+`. Chon tab do roi bam **Tao tab nay tren Google**. Tool hoi Google mot lan
khi chon sheet; neu vua them, xoa hoac doi ten tab tren Google thi bam **Kiem tra Google** de cap nhat. **Tai sheet**
gap tab khong co tren Google thi hoi giu lai hay bo khoi tool.

## Xoa tab tren Google

Chon tab da co tren Google roi bam **Xoa tab tren Google** o goc duoi ben trai (can share quyen **Editor** cho service account). Go lai dung
ten tab thi nut xoa moi sang. Tool sao luu gia tri cac o thanh `.tsv` trong `Library/SheetBackup` (khong gom cong thuc va
dinh dang) roi xoa. Ctrl+Z trong Unity khong lay lai duoc, muon khoi phuc nguyen ban thi dung lich su phien ban cua Google.
Google khong cho xoa tab cuoi cung.

Tab trong tool, script va asset da sinh van giu; bam tiep **Xoa tab** neu muon bo khoi tool.

## Sua header loi

Tab **Cot** hien cot loi header mau do kem nut **Sua**. Bam de mo khung sua ngay duoi dong do:

- Danh sach lua chon: ten enum hoac kieu kem assembly ghi nho, ben phai la so gia tri trong cot doc duoc (vi du `6/6`).
  Lua chon doc duoc het va hon han cac lua chon khac co **★ khuyen dung** va duoc chon san. Hien 3 lua chon dau, con
  lai bam **Xem them**.
- O header ben duoi sua tay duoc, dong duoi bao ngay kieu C# va so gia tri doc duoc.
- **Ap dung**: sua o header trong tool (to vang). Tab da co tren Google thi bam **Ghi de len Google** de luu len
  sheet that.

Enum trung ten thi tool tu chon, khong can sua header: enum co ten day du dung bang chu tren header, roi enum cung
assembly voi script sinh ra. Tool chi tu chon khi enum do doc duoc het gia tri trong cot va khong enum nao doc duoc nhieu
hon; cot do co nhan **tu chon** o tab **Cot**. Muon chi dinh han thi ghi ten day du hoac them `@Assembly`, vi du
`s_Rarity:RarityType@Assembly-CSharp`. Tab **Du lieu** cung sua duoc o A1 va header bang bam dup.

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

## Tao tab moi

1. Bam **+ Them tab** o cuoi cot Tabs. Tab moi chi nam trong tool, co san o A1, cot `n_Id`, `s_Name` va mot dong trong.
2. Sua **Ten tab**, bam dup vao o A1 (ten class), header hoac o du lieu de sua.
3. **+ Cot** chon kieu, **+ Cot enum** chon enum co trong project, roi go ten field ngay tren header. **+ Dong** them dong
   trong. Chon mot o roi bam **Xoa dong** / **Xoa cot** de xoa.
4. **Tao tab nay tren Google** (can share quyen **Editor** cho service account). Tab tren Google co dinh dang, ghi chu
   header va dropdown enum.

Khong day len Google cung dung duoc: Generate Script / Asset chay voi tab trong tool. Sau khi tab da co tren Google thi
chi sua duoc o du lieu trong tool, them cot hay doi header thi lam tren Google.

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
