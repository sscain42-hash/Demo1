# Ekko Sword — 3D Model

Thanh kiếm công nghệ Zaun lấy cảm hứng từ Ekko (Liên Minh Huyền Thoại), dựng
procedural bằng Blender 5.0 qua ViperMesh Blender MCP.

## Files

| File | Nội dung |
|---|---|
| `ekko_sword.blend` | Scene gốc, có camera + 3 đèn area + world tối |
| `ekko_sword.fbx` | Export cho Unity/engine khác (scale 1 đơn vị = 1 m) |
| `ekko_sword.glb` | Export glTF để xem/preview trên web |
| `ekko_sword_gen.py` | Script dựng toàn bộ model (chạy lại được) |
| `preview.png` | Render EEVEE 900×1350 |

## Model

- **Object**: `Ekko_Sword` (1 mesh duy nhất), 3.371 verts / 3.238 faces
- **Kích thước**: 0.33 × 0.064 × 1.133 m (dài ~1.13 m)
- **Pivot**: tại chuôi (z = -0.155) — đúng vị trí tay cầm, thuận lợi khi gắn vào socket tay nhân vật
- **Transform**: đã apply (location/rotation/scale = 1)
- **UV**: có `UVMap`, chưa unwrap thủ công

### Bộ phận

1. **Blade** — tiết diện 12 điểm, lưỡi thuôn, 2 dải phát sáng cyan dọc mép cắt và
   đường "fuller" phát sáng giữa sống lưỡi, mũi năng lượng phát sáng.
2. **Guard** — đĩa "time core" tròn: vành đồng, vòng phát sáng, 12 vạch số đồng hồ,
   4 nan hoa 2 mặt, hub lục giác + lõi phát sáng, 2 sừng góc cạnh.
3. **Grip** — chuôi quấn 7 vòng xen kẽ đồng/đen.
4. **Pommel** — đế lục giác + viên "time gem" phát sáng.

### Materials (Principled BSDF)

| Material | Base | Metallic | Rough | Emission |
|---|---|---|---|---|
| `Ekko_Steel` | 0.46 0.50 0.56 | 1.0 | 0.30 | – |
| `Ekko_EnergyEdge` | 0.02 0.22 0.30 | 0.0 | 0.25 | cyan `(0.02, 0.55, 1.0)` × 1.45 |
| `Ekko_DarkMetal` | 0.035 0.040 0.050 | 0.95 | 0.40 | – |
| `Ekko_Brass` | 0.55 0.36 0.09 | 1.0 | 0.28 | – |
| `Ekko_Grip` | 0.020 0.023 0.030 | 0.15 | 0.85 | – |
| `Ekko_TimeGem` | 0.02 0.22 0.16 | 0.0 | 0.15 | teal `(0.05, 0.95, 0.65)` × 1.8 |

## Dùng trong Unity

1. Copy `ekko_sword.fbx` vào `Assets/`.
2. Model Import Settings:
   - **Scale Factor**: 1
   - **Convert Units**: bật (FBX xuất theo mét)
   - **Normals**: Import
   - **Materials**: Extract Materials (hoặc dùng material có sẵn)
3. Phần phát sáng cần bloom: bật **Bloom** trong Volume (URP) hoặc dùng
   material emissive + post-processing.
4. Gắn vào socket tay: pivot đã ở chuôi nên chỉ cần `Snap` theo vị trí tay.

## Chạy lại / chỉnh sửa

```python
# trong Blender Scripting workspace
exec(compile(open(r"D:\Demo1\character_model\ekko_sword\ekko_sword_gen.py").read(),
             "ekko_sword_gen.py", "exec"))
```

Các tham số chỉnh nhanh trong script:

- `BLADE_W`, `BLADE_T` — độ rộng / độ dày lưỡi
- `ZS`, `SCALES` — biên dạng thon dọc lưỡi
- `PROFILE` + `EDGE_SEGMENTS` — tiết diện và các mặt phát sáng
- `M_EDGE` / `M_GEM` — cường độ phát sáng
- khối `render rig` — camera, đèn, độ phân giải

## Ghi chú

- Model dạng prop tĩnh, **chưa rig**; nếu cần animate thì thêm armature hoặc gắn
  trực tiếp vào bone tay của nhân vật.
- 118 face có UV degenerate (các mặt phát sáng mỏng) — không ảnh hưởng hiển thị,
  chỉ cần lưu ý nếu bake lightmap.
