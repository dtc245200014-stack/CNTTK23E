# Bài 6 — RabbitMQ và xử lý nền

README này là hướng dẫn nộp và chạy chung cho hai solution trong thư mục. Nội dung theo yêu cầu chấm của cô; hai README trong từng solution vẫn được giữ để ghi hướng dẫn riêng.

## Project được tính

Bài có **4 project ứng dụng** theo yêu cầu chấm và giữ nguyên 2 project thư viện hợp đồng dùng chung:

| Nhóm | Project | Vai trò |
|---|---|---|
| Ứng dụng 1 | `TaskQueueDemo/src/MessageSender` | Tạo `TaskMessage`, serialize JSON và gửi vào `demo.task.queue`. |
| Ứng dụng 2 | `TaskQueueDemo/src/TaskProcessor` | Worker nền nhận, xử lý, rồi ACK hoặc NACK message. |
| Ứng dụng 3 | `AsyncQueueSubmissionSystem/src/Submission.Api` | Nhận bài qua HTTP, kiểm tra dữ liệu và publish grading job. |
| Ứng dụng 4 | `AsyncQueueSubmissionSystem/src/Grading.Worker` | Worker nền chấm giả lập và ACK sau khi xử lý. |
| Hợp đồng dùng chung, giữ lại | `TaskQueueDemo/src/Messaging.Contracts` | Chứa `TaskMessage` và tên queue của demo. |
| Hợp đồng dùng chung, giữ lại | `AsyncQueueSubmissionSystem/src/EduSubmit.Contracts` | Chứa request, response, grading job và tên queue EduSubmit. |

Hai solution riêng, không nhân đôi: `TaskQueueDemo/TaskQueueDemo.slnx` và `AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx`. Mỗi solution có ba project; tổng cộng sáu `.csproj`, trong đó bốn project ứng dụng ở trên là số được tính theo thông báo của cô.

## Ba nội dung giải thích

1. **Vì sao API trả 202:** `202 Accepted` xác nhận API đã kiểm tra yêu cầu và xếp job thành công vào RabbitMQ; worker chưa chắc đã chấm xong. Vì vậy API không chờ điểm để trả `200`.
2. **Luồng và ACK:** client gửi HTTP POST → `Submission.Api` tạo submission và publish `GradingJobMessage` vào queue bền vững `edusubmit.grading.jobs` → `Grading.Worker` nhận, chấm giả lập và chỉ ACK sau khi hoàn tất. Demo `TaskQueueDemo` cũng dùng producer, JSON message, queue `demo.task.queue` và consumer.
3. **Ready, Unacked và bảo đảm giao:** `Ready` là message đang đợi worker; `Unacked` là message đã giao nhưng chưa ACK/NACK. Nhiều consumer trên cùng queue là competing consumers: mỗi message được giao cho một consumer. Nếu worker mất kết nối trước ACK, RabbitMQ có thể giao lại message; đó là at-least-once và có thể xử lý lặp, không phải exactly-once.

## Cấu hình và chuẩn bị

- .NET SDK mục tiêu: .NET 10.
- RabbitMQ AMQP: `localhost:5673`; trang quản trị: `http://localhost:15673`.
- Submission API: `http://localhost:5000`.
- Cấu hình hai ứng dụng dùng `localhost:5673` trong `appsettings.json`; có thể override bằng biến môi trường .NET. Không đổi sang cổng 5672.
- Không đưa thông tin đăng nhập thật vào tệp cấu hình/PR. Với broker cục bộ dùng tài khoản đã được cấu hình trên máy.

Trước khi chạy, mở Docker Desktop nếu dùng broker bằng Docker. Chỉ khởi động container `edusubmit-rabbitmq` nếu container đúng tên đã tồn tại và đang dừng; không dừng/xóa container khác, không xóa volume. Nếu container không tồn tại hoặc cổng bị chiếm, dừng và xác minh cấu hình broker thay vì tự thay đổi dịch vụ khác.

```powershell
docker ps -a --filter "name=^/edusubmit-rabbitmq$"
Test-NetConnection localhost -Port 5673
Test-NetConnection localhost -Port 15673
```

Nếu container riêng đã tồn tại nhưng dừng:

```powershell
docker start edusubmit-rabbitmq
docker ps --filter "name=^/edusubmit-rabbitmq$"
```

## Build hai solution

Mở PowerShell tại thư mục `Bai6`:

```powershell
Set-Location "D:\Code_demo\Bai1\CNTTK23E\Giàng Minh Vũ - dtc245200014\Bai6"
dotnet build .\TaskQueueDemo\TaskQueueDemo.slnx
dotnet build .\AsyncQueueSubmissionSystem\AsyncQueueSubmissionSystem.slnx
```

## Chạy tuần tự

### Demo `TaskQueueDemo`

1. Xác nhận broker theo phần chuẩn bị ở trên.
2. Cửa sổ PowerShell thứ nhất, từ `Bai6`:

   ```powershell
   dotnet run --project .\TaskQueueDemo\src\MessageSender
   ```

   Mặc định producer gửi năm message `TASK-0001` đến `TASK-0005` vào `demo.task.queue` rồi thoát.
3. Cửa sổ PowerShell thứ hai:

   ```powershell
   dotnet run --project .\TaskQueueDemo\src\TaskProcessor -- --Worker:Name=W1
   ```

   Worker log từng message và ACK sau khi xử lý. Dừng bằng `Ctrl+C`.
4. Thử retry có chủ ý bằng producer với tên task `TEMP-FAIL-ONCE-demo` hoặc `TEMP-FAIL-ALWAYS-demo`; xem `TaskQueueDemo/README.md` để biết giới hạn retry. Không gửi payload thử vào queue khác.

### `AsyncQueueSubmissionSystem`

1. Cửa sổ RabbitMQ: xác nhận đúng broker/cổng `5673`.
2. Cửa sổ API, từ `Bai6`:

   ```powershell
   dotnet run --project .\AsyncQueueSubmissionSystem\src\Submission.Api
   ```

   API lắng nghe `http://localhost:5000`.
3. Cửa sổ worker:

   ```powershell
   dotnet run --project .\AsyncQueueSubmissionSystem\src\Grading.Worker
   ```

   Worker mặc định là `W1`, chờ hai giây trước khi chấm. Có thể chạy worker thứ hai ở cửa sổ riêng với `$env:WORKER_NAME = "W2"`. Dừng worker bằng `Ctrl+C`; delivery chưa ACK sẽ được broker giao lại khi kết nối đóng.
4. Dùng REST Client mở `AsyncQueueSubmissionSystem/requests.http` để chạy health, submit, status, validation và BT1/BT2. Mỗi request có dòng `# Mong đợi` riêng.

Kết quả mong đợi: API health trả `200`; POST hợp lệ trả `202` cùng `submissionId`, `statusUrl`, `status=Processing`; GET ID hợp lệ trả `200`; ID lạ trả `404`; JSON lỗi, thiếu/whitespace `answerText`, hoặc priority ngoài 1–3 trả `400`. Khi publish thất bại vì broker không khả dụng, API trả `500`, không trả `202` giả. Priority chỉ được ghi log/điều chỉnh delay theo code hiện có; queue không được cấu hình RabbitMQ priority.

Worker in điểm giả lập (`>=80` ký tự: 10; `>=40`: 8; `>=12`: 6; ngắn hơn: 3). Luồng Bài 6 là một chiều; worker không cập nhật API, nên status vẫn `Processing` sau khi chấm.

## Bảng phá thử

Kết quả ở cột quan sát chỉ được điền sau khi ca chạy thật. Khi chưa chạy ghi **Chưa chạy**. Ảnh được để trống/chờ bổ sung; ảnh minh chứng sẽ thêm sau vào thư mục `anh/` và nhúng vào cột cuối.

| Ca | Thao tác | Dự đoán theo yêu cầu | Kết quả quan sát | Giải thích / giới hạn an toàn | Ảnh |
|---|---|---|---|---|---|
| CD1 | Chạy producer và một worker của `TaskQueueDemo`. | Producer gửi năm task; worker xử lý và ACK; queue hết message. | **Chưa chạy trong lượt cập nhật này.** | Chạy theo hướng dẫn demo; xác nhận log producer/worker và Ready/Unacked trước khi ghi đã quan sát. | Chờ ảnh CD1; không có ảnh giả. |
| CD2 | Chạy API, POST hợp lệ và worker của `AsyncQueueSubmissionSystem`. | API trả `202`; worker in `Da cham` rồi ACK. | **Chưa chạy trong lượt cập nhật này.** | Status API cơ bản vẫn `Processing` sau chấm vì không có callback worker → API. | Chờ ảnh CD2; không có ảnh giả. |
| PT1 | POST thiếu `answerText` | Kịch bản cô nêu: API trả `202`, worker lỗi và message ở `Unacked=1`. | **Chưa chạy. Code hiện tại trả `400`, không publish.** | Không làm yếu validation BT1. Vì thế kịch bản 202/Unacked không thể xảy ra với code hiện tại; nếu muốn minh họa đúng hành vi lỗi phải dùng nhánh thử nghiệm và broker/queue dùng riêng, payload giả, không có dữ liệu thật. Worker hiện tại cũng từ chối job thiếu trường và NACK không requeue. Không chạy ca này trên queue thật. | Chờ ảnh PT1; không có ảnh giả. |
| PT2 | Khi broker bài không khả dụng, POST một request hợp lệ. | HTTP `500`; log server có lỗi kết nối RabbitMQ (`BrokerUnreachableException` hoặc lỗi kết nối bọc bên trong); không có `202`. | **Chưa chạy** | Không dừng broker đang phục vụ dự án khác. Chỉ kiểm tra trong môi trường cô lập/đã xác nhận không có dữ liệu cần giữ. API trả Problem 500, không đưa chi tiết exception ra response. | Chờ ảnh PT2; không có ảnh giả. |
| PT3a | Gửi một job, worker W1 đang chấm thì dừng W1 trước ACK. | Queue chuyển `Unacked=1` sang `Ready=1`, `Unacked=0` sau khi connection đóng. | **Chưa chạy** | Chỉ thử trên queue của bài với job giả lập; đợi W1 thoát hẳn trước khi đọc trạng thái. | Chờ ảnh PT3a; không có ảnh giả. |
| PT3b | Bật worker W2 để nhận lại job PT3a. | Log có `GIAO LAI`, worker chấm xong và ACK; queue trở về `Ready=0`, `Unacked=0`. | **Chưa chạy** | Cờ `Redelivered` của RabbitMQ được log riêng; xử lý lặp vẫn có thể xảy ra trong bảo đảm at-least-once. | Chờ ảnh PT3b; không có ảnh giả. |
| PT4a | Tắt worker, gửi ba bài hợp lệ. | Queue có `Ready=3`, `Unacked=0`. | **Chưa chạy** | Chỉ chạy với ba job thử trong queue của bài; kiểm tra không có consumer trước khi gửi. | Chờ ảnh PT4a; không có ảnh giả. |
| PT4b | Bật worker trở lại và chờ xử lý. | Ba job được nhận/ACK; queue về `Ready=0`, `Unacked=0`. | **Chưa chạy** | Chỉ ghi kết quả sau khi log worker và số liệu queue cùng xác nhận. | Chờ ảnh PT4b; không có ảnh giả. |

**Đối chiếu PT1:** yêu cầu phá thử 202 với `answerText` thiếu mâu thuẫn với yêu cầu BT1/validation an toàn và implementation đang có. Không biến kết quả dự đoán thành kết quả quan sát, không sửa API để chấp nhận bài thiếu dữ liệu. Cách thử cô lập nếu giảng viên yêu cầu: tạo nhánh thử nghiệm riêng, dùng queue/broker tách biệt và submission giả, không dùng queue hoặc dữ liệu thật; phục hồi môi trường thử sau khi kết thúc.

## RabbitMQ và xử lý lỗi

- Queue durable và message persistent giúp giữ message qua restart broker theo cấu hình, nhưng không thay thế database lưu submission.
- `Ready` là số message chờ; `Unacked` là số message đã giao mà chưa settle. Với `autoAck=false`, chỉ ACK sau xử lý thành công.
- Lỗi xử lý tạm thời của `TaskProcessor` được NACK/requeue có giới hạn; payload sai bị NACK không requeue. `Grading.Worker` để delivery chưa ACK khi dừng giữa lúc chấm, để broker giao lại sau khi channel/connection đóng.
- At-least-once có thể xử lý lặp; exactly-once không được bảo đảm. Ứng dụng thật cần thao tác idempotent theo ID.
- Không xóa queue hoặc volume để thử; không chạy `docker compose down -v`; không dừng container không thuộc bài.

## `.gitignore` và phạm vi nộp

Mỗi solution có `.gitignore` loại `bin/`, `obj/`, `.vs/`; Async solution cũng loại `.idea/`, tệp user/log/temp, `.env`, secrets và appsettings cục bộ. Không đưa thư mục build, credential hoặc dữ liệu của dự án khác vào bài/PR. Kiểm tra trước khi nộp:

```powershell
git status --short
git ls-files | Select-String '(^|/)bin/|(^|/)obj/|(^|/)\.vs/'
```

## Trạng thái kiểm chứng

Kiểm tra ngày 17/12/2026 tại workspace:

- `dotnet build .\TaskQueueDemo\TaskQueueDemo.slnx --no-restore`: thành công, 0 warning, 0 error.
- `dotnet build .\AsyncQueueSubmissionSystem\AsyncQueueSubmissionSystem.slnx --no-restore`: thành công, 0 warning, 0 error.
- API chạy cục bộ trên `http://localhost:5000`: `GET /` trả 200; GET ID 9999 trả 404; POST thiếu `answerText`, answer whitespace, JSON sai và priority 9 đều trả 400.
- POST hợp lệ khi RabbitMQ không chạy trả 500. Log API ghi `RabbitMQ.Client.Exceptions.BrokerUnreachableException` do `localhost:5673` từ chối kết nối; API không trả 202.
- POST priority 3 cũng đi qua kiểm tra priority nhưng trả 500 do broker không khả dụng; chưa xác minh được kết quả `202` khi broker chạy.
- Chưa xác minh POST 202, GET status ID vừa tạo, priority 3 qua broker, log chấm/ACK của worker hoặc queue Ready/Unacked. Docker Engine không kết nối được; cổng 5673 và 15673 đóng nên không khởi động broker hay chạy PT1–PT4.
- `requests.http` chưa được chạy qua REST Client; các dòng `# Mong đợi` là kết quả dự kiến từ code, không phải bằng chứng đã chạy.

## Tài liệu chi tiết

- [TaskQueueDemo](TaskQueueDemo/README.md)
- [AsyncQueueSubmissionSystem](AsyncQueueSubmissionSystem/README.md)
