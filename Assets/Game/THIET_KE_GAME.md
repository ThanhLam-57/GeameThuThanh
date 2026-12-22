# Giữ Thành — thiết kế game

Game giữ thành tự đánh. Người chơi không điều khiển từng lính mà xây công trình, công trình tự sinh lính theo đợt.
Mọi con số dưới đây nằm trong `Assets/Game/GameConfig.asset` và chỉnh được trong Inspector.

## Vòng chơi

1. **Menu chính** → chọn màn (mở dần từ màn 1 đến màn 20).
2. **Trong trận**: tường thành ở bên trái, quân xác sống kéo đến từ bên phải theo lịch của màn.
   - Dùng **Vàng** xây công trình vào 12 ô (4 cột × 3 hàng), nâng cấp hoặc phá bỏ.
   - Cứ mỗi **đợt** (9 giây), mọi công trình cùng xuất quân. Số lính mỗi đợt của một công trình = cấp của nó.
   - Hàng ô → làn dọc trên chiến trường; cột phải → đứng trước, cột trái → đứng sau.
   - **Thua** khi máu tường về 0. **Thắng** khi địch đã ra hết và bị hạ hết (màn boss: phải hạ boss).
3. **Kết thúc trận** (thắng hay thua): nhận **Linh hồn** = tổng tiền thưởng của địch đã hạ, cộng thưởng lần đầu thắng màn.
4. **Học viện chiến lược** (cây nâng cấp): dùng Linh hồn mở công trình mới, tăng tường, vàng, sức lính, mở kỹ năng.
5. **Tái thiết vương quốc**: sau khi thắng màn 20, có thể xoá Linh hồn, nâng cấp và tiến độ màn để nhận 1 **Vương miện**.
   Mỗi Vương miện: +10% sát thương, +10% máu lính, +10% vàng, giữ vĩnh viễn.

## Tiền

| Tiền | Kiếm từ | Dùng cho | Tồn tại |
|---|---|---|---|
| Vàng | vàng khởi đầu, thu nhập mỗi giây, hạ địch | xây, nâng cấp | trong một trận |
| Linh hồn | hạ địch, thắng màn lần đầu | cây nâng cấp | giữ giữa các trận |
| Vương miện | tái thiết | thưởng vĩnh viễn | vĩnh viễn |

Khởi đầu: 40 vàng, thu nhập 1 vàng/giây, tường 600 máu.

## Công trình

| Công trình | Lính | Giá xây | Giá nâng cấp gốc | Mở bằng Linh hồn |
|---|---|---|---|---|
| Nhà dân | Nông dân | 10 | 12 | có sẵn |
| Trường bắn | Cung thủ | 35 | 40 | 30 |
| Doanh trại | Kỵ sĩ | 90 | 100 | 120 |
| Tháp phép | Pháp sư | 220 | 240 | 300 |
| Nhà nguyện | Tu sĩ (hồi máu) | 300 | 320 | 450 |
| Chuồng ngựa | Kỵ binh | 600 | 650 | 700 |
| Thánh điện | Thánh kỵ sĩ | 1500 | 1600 | 1200 |
| Học viện phép | Đại pháp sư | 4000 | 4200 | 2500 |

- Xây thêm công trình cùng loại: giá × 1,7 cho mỗi cái đã có.
- Nâng từ cấp k lên k+1: giá nâng cấp gốc × 1,6^(k−1). Cấp tối đa 10.
- Phá bỏ: hoàn 50% số vàng đã bỏ vào (nâng được bằng cây nâng cấp).

## Địch theo màn

- Mỗi màn có **ngân sách sức mạnh** = 35 × 1,35^(màn−1). Giá sức mạnh: Nông dân 1, Cung thủ 2, Kỵ sĩ 5, Pháp sư 7, Tu sĩ 10, Kỵ binh 15, Thánh kỵ sĩ 30.
- Loại địch mở dần: Cung thủ từ màn 2, Kỵ sĩ 3, Pháp sư 5, Kỵ binh 8, Tu sĩ (hồi máu cho địch) 9, Thánh kỵ sĩ 11.
- Màn càng cao, địch càng nghiêng về loại mạnh (đỡ đông quá mà vẫn khó hơn).
- Địch kéo đến theo **toán**: mỗi toán có sức mạnh 4 + 2,5 × (màn−1), ra cùng lúc trên cùng một làn.
- Thời lượng thả quân: 50 + 5 × màn giây. Nhịp thả tăng dần: đầu màn 40%, cuối màn 160% mức trung bình.
- Máu và sát thương địch: +6% mỗi màn.
- Khi địch đã ra hết, hai bên tự đi tìm nhau trên toàn bản đồ để trận không bị kẹt.
- **Màn boss** 5, 10, 15, 20: Chúa Tể Xương (Thánh kỵ sĩ xác sống to gấp đôi, 4000 máu ở màn 5, +60% mỗi boss sau, sát thương ×5)
  xuất hiện ở 60% thời lượng.
- Mùa: màn 1–7 mùa xuân, 8–14 mùa thu, 15–20 mùa đông.
- Tiền thưởng khi hạ: Nông dân 1, Cung thủ 3, Kỵ sĩ 6, Tu sĩ 10, Pháp sư 8, Kỵ binh 18, Thánh kỵ sĩ 36, boss 500.
  Vàng nhận = tiền thưởng; Linh hồn cuối trận = tổng tiền thưởng (thắng hay thua đều nhận), cộng 25 × màn khi thắng màn đó lần đầu.

## Cây nâng cấp

Giá mỗi bậc = giá gốc × 2^(bậc đã mua).

| Nhánh | Nâng cấp | Hiệu quả mỗi bậc | Bậc | Giá gốc | Cần |
|---|---|---|---|---|---|
| Kinh tế | Kho lương | +20 vàng khởi đầu | 5 | 10 | |
| | Thuế chợ | +0,5 vàng/giây | 5 | 20 | Kho lương |
| | Treo thưởng | +15% vàng khi hạ địch | 4 | 40 | Thuế chợ |
| | Thợ phá dỡ | +15% hoàn vàng khi phá | 2 | 30 | Kho lương |
| Thành | Tường đá | +25% máu tường | 5 | 15 | |
| | Thợ xây | tường tự hồi 0,3% máu/giây | 3 | 60 | Tường đá |
| | Lính gác | +3 cung thủ đứng trên tường | 3 | 80 | Tường đá |
| Quân | Lò rèn | +8% sát thương | 5 | 25 | |
| | Giáp xích | +8% máu lính | 5 | 25 | |
| | Thao luyện | −7% thời gian giữa hai đợt | 4 | 50 | Lò rèn |
| | Hành quân | +10% tốc độ chạy | 3 | 40 | Giáp xích |
| Kỹ năng | Mưa tên | mở kỹ năng; mỗi bậc thêm sát thương | 3 | 100 | Trường bắn |
| | Kèn xung trận | mở kỹ năng; mỗi bậc mạnh và lâu hơn | 3 | 150 | Doanh trại |
| Công trình | Mở 7 loại công trình | theo bảng công trình | 1 | | lần lượt |

## Kỹ năng chủ động

- **Mưa tên** (hồi 25 giây): bấm nút rồi bấm vào chiến trường; sau 0,6 giây gây 40/70/110 sát thương lên mọi địch trong bán kính 2,5.
- **Kèn xung trận** (hồi 40 giây): toàn quân +25/35/45% sát thương và tốc độ trong 6/8/10 giây.

## Chiến trường và AI

- Tường ở x = −15. Quân mình đi ra từ sau tường, tiến sang phải; địch vào từ bên phải, tiến sang trái.
- Lính tìm địch trong bán kính phát hiện (quân mình 9, địch 6); không thấy thì tiếp tục hành quân.
- Quân mình tiến tới giữa sân (x = 6) thì đứng giữ trận. Địch tới tường thì đứng lại đánh tường.
- Lính đánh xa của địch bắn tường khi không có lính nào trong tầm.
- Cung thủ trên tường (Lính gác) đứng yên, bắn mọi địch trong tầm.

## Điều khiển

- Bấm ô trống → chọn công trình. Bấm công trình → nâng cấp / phá bỏ.
- Nút tốc độ 1×/2×/3× (phím 1/2/3), tạm dừng (Space), Q Mưa tên, W Kèn xung trận, M bật/tắt nhạc,
  Esc huỷ chọn hoặc mở menu tạm dừng (có Đầu hàng).

## Công cụ

- **Tools → Giữ Thành → Tạo game (config + scene)**: tạo `GameConfig.asset` (nếu chưa có) và dựng lại `Assets/Scenes/Game.unity`.
- **Tools → Giữ Thành → Tạo lại GameConfig**: ghi đè danh sách công trình, địch và nâng cấp về mặc định.
- **Tools → Giữ Thành → Xoá file lưu**: chơi lại từ đầu.
- `AutoPlayBot` (Scripts/Game/Testing): bot tự chơi để thử độ khó, ghi kết quả từng màn vào Console.

## Kết quả thử bằng bot

Bot chơi đơn giản (gần như chỉ xây nhà dân và cung thủ, nâng cấp cái rẻ nhất), nên người chơi thật sẽ làm tốt hơn:
- Với địch +4%/màn, ngân sách ×1,34: bot thắng liền 18 màn, kẹt ở màn 19.
- Với địch +10%/màn, ngân sách ×1,40: bot kẹt ở màn 7.
- Số liệu hiện tại (+6%, ×1,35): bot thắng 10/10 màn đầu không phải đánh lại; màn 1–6 tường không mất máu,
  màn 7 tường còn 589/1050. Màn 11–20 chưa chạy lại với mức này. Trận boss khá dài (màn 10 hết khoảng 400 giây thời gian trận).
