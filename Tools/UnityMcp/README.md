# Unity MCP — đường gọi nhanh

`invoke-unity-mcp.mjs` gọi tool của plugin Unity MCP bằng cách POST thẳng tới
HTTP API của plugin (`http://localhost:26560/api/tools/{tool}`, host/token đọc từ
`UserSettings/AI-Game-Developer-Config.json`). Bỏ qua cold-start của
`unity-mcp-cli` (spawn node + nạp bundle + đọc credential + probe mỗi lần gọi):
đo thực tế call tầm thường giảm từ ~0,45–0,64 s xuống ~0,05–0,15 s, và chờ hết
compile dùng poll 250 ms thay vì ngủ mù.

## Cách dùng

```powershell
# Đặt trong project root. Gộp nhiều lệnh vào cùng một lần gọi shell để không
# phải trả chi phí spawn PowerShell (~1 s) cho từng lệnh riêng lẻ.

node Tools/UnityMcp/invoke-unity-mcp.mjs rql-query --query "editor | select isPlaying isCompiling"
node Tools/UnityMcp/invoke-unity-mcp.mjs rql-query --query "console | where logType == ""Error"" | sort sequence desc | first 3 | select sequence message"
node Tools/UnityMcp/invoke-unity-mcp.mjs csharp-exec --input-file C:\Users\tiene\AppData\Local\Temp\opencode\args.json

# Sau khi sửa .cs: chờ Editor compile xong + plugin nối lại, thay cho Start-Sleep
node Tools/UnityMcp/invoke-unity-mcp.mjs --wait-ready 120

# Ép đi qua unity-mcp-cli (gọi thẳng node, tự thêm --no-start/--url/--token khi server đang lên);
# --idempotent cho phép tự retry khi domain reload làm đứt kết nối giữa chừng
node Tools/UnityMcp/invoke-unity-mcp.mjs tests-run --input-file tests.json --use-cli --idempotent
```

Quy tắc sử dụng (xem thêm mục "Unity MCP via CLI" trong
`.opencode/skills/demo1-project/SKILL.md`):

- Ưu tiên `rql-query` cho việc đọc trạng thái; `csharp-exec` tốn chi phí biên
  dịch Roslyn mỗi lần gọi (lần đầu sau reload ~5 s) — gom nhiều việc vào một snippet.
- Không `Start-Sleep` mù sau `AssetDatabase.Refresh`: dùng `--wait-ready`.
- Tool mutating không được tự động retry khi kết nối đứt — chỉ retry với tool
  read-only hoặc khi truyền `--idempotent`.
- Token chỉ đọc từ config, không in ra log.

## Defender exclusion (tuỳ chọn, cần quyền admin)

Trên máy này việc spawn tiến trình mới (`powershell.exe`, `node`) chậm bất thường
(~1 s/spawn). Nếu muốn loại trừ quét real-time cho thư mục CLI, chạy trong
PowerShell **Run as Administrator** một lần:

```powershell
Add-MpPreference -ExclusionPath "C:\Users\tiene\AppData\Roaming\npm\node_modules\unity-mcp-cli"
```
