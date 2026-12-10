# Zaun Character — 3D Model

Nhân vật stylized dựng theo concept art: tóc bạc dựng đứng, xăm đỏ trên mặt /
vai / bụng, áo da cụt với dây đai chéo và khóa đồng, găng tay da có khóa,
quần túi hộp, vải đen-đỏ quanh gối và boots đỏ.

Dựng bằng **Blender 5.0 + ViperMesh Blender MCP** (`execute_code`), có tham
khảo guidance `character-animation-export.md`, `visual-presentation.md`,
`scene-operations.md` và `spatial-validation.md` của skill.

## Files

| File | Nội dung |
|---|---|
| `ekko_character.blend` | Scene gốc: mesh, 11 materials, camera + 3 đèn area |
| `ekko_character.fbx` | 615 KB — import vào Unity/Unreal |
| `ekko_character.glb` | 957 KB — xem web / glTF viewer |
| `ekko_character_gen.py` | Script dựng lại toàn bộ (chạy trong Blender) |
| `preview.png` | Render EEVEE 900×1350, view transform `Standard` |
| `README.md` | File này |

## Thông số model

- Object: `Ekko_Character` — **13.464 verts / 13.215 faces**, 1 mesh duy nhất
- Kích thước: **1.486 × 0.298 × 1.880 m** (tay xòe ngang ~A-pose)
- Pivot: `(0, 0, 0)` — đặt tại giữa hai bàn chân, sát mặt đất
- Transform đã apply, có `UVMap` (164 face UV degenerate ở chi tiết mỏng)
- **Chưa rig / chưa weight** — đây là prop tĩnh dạng T/A-pose

## Phần tạo hình

| Khu vực | Chi tiết |
|---|---|
| Đầu | Hình ellipsoid, mắt đỏ, lông mày, mũi, miệng, 2 vạch xăm đỏ dưới mắt |
| Tóc | Cap + 13 spike ngắn + 6 bang xéo + 2 side lock, chất liệu bạc khói |
| Thân | Torso thuôn (vai rộng, eo nhỏ), áo cụt chồng lên, cổ cao, 2 dây chéo chữ V + 4 khóa đồng, 2 panel ngực, xăm xoáy ốc + lửa trên bụng |
| Tay | Vai tròn, cánh tay trần có vạch xăm đỏ, braces da + dải đỏ + 5 khóa đồng, găng hở đầu ngón |
| Chân | Quần túi hộp 2 bên có nắp + khóa, dải đùi + khóa, vải đỏ phủ gối, ống chân da, boots có đế đỏ, 2 dải + khóa mỗi bên |

## Materials (Principled BSDF)

`ZC_Skin`, `ZC_HairSilver`, `ZC_Leather`, `ZC_LeatherLight`, `ZC_Cloth`,
`ZC_RedLeather`, `ZC_Brass`, `ZC_Tattoo`, `ZC_EyeWhite`, `ZC_RedIris`, `ZC_Dark`.

Không có texture ngoài — toàn bộ màu nằm trong material, nên export không phụ
thuộc file ảnh nào.

## Dùng trong Unity

1. Kéo `ekko_character.fbx` vào `Assets/`.
2. Import Settings:
   - Scale Factor = 1, Convert Units = on
   - Normals = Import, Material Creation Mode = Standard
3. Model đang **A-pose, chưa rig**. Để animation:
   - Dùng armature có sẵn của project và retarget, hoặc
   - Mở `.blend`, thêm Rigify human metarig rồi bind weights (xem skill
     `character-animation-export.md` để kiểm tra từng bước).
4. Pivot ở chân nên chỉ cần đặt transform-position lên mặt đất.

## Chạy lại script

```python
exec(compile(open(r"D:\Demo1\character_model\ekko_character\ekko_character_gen.py").read(),
             "ekko_character_gen.py", "exec"))
```

Tham số chỉnh nhanh: `torso_rings` / `top_rings` (dáng người), khối
`spikes` + `bangs` (tóc), `SKIN` / `LEATHER` / `RED` (màu), khối `render rig`
(camera, đèn, view transform).

## Giới hạn

- Đây là bản **stylized low-poly** dựng procedural từ primitives/loft — không
  phải sculpt/traceslate theo từng nếp gấp như concept art.
- UV tự sinh, chưa unwrap thủ công → chưa sẵn sàng bake texture chi tiết.
- Chưa rig, chưa blendshape, chưa phân tách từng bộ phận để animate riêng.
