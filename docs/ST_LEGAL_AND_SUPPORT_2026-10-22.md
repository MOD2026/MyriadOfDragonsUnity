# ST-LEGAL-01 and ST-SUPPORT-02 (2026-10-22)

Not legal advice. The owner chose no lawyer; confirm every item with a qualified professional before relying on it.
Sources named by ST: Singapore PDPC key-concepts guidance (2022), Malaysia PDPA 2010 (Act 709), Malaysia cross-border transfer guidance, Singapore PDPC transfer guidance.

## 1. PDPA checklist (Singapore PDPA + Malaysia PDPA 2010)

| Topic | The game already does | Gap | One-line fix |
|---|---|---|---|
| Consent | Consent screen: analytics and crash reports are opt-in (off until accepted). Age gate 13+. | No evidence that every purpose has consent or another lawful basis; withdrawal handling not confirmed. | Map each purpose, record consent where required, give a withdrawal control in Settings. |
| Notice | Privacy page names Singapore hosting, Google Cloud, Unity Gaming Services, Google Play Billing. | A complete in-app privacy notice (purposes, providers, retention, transfers, rights) is not evidenced. | Show a plain privacy notice before collection; keep it reachable in Settings. |
| Purpose limitation | Analytics and crash reporting are consented separately. | No documented purpose map proving account, gameplay, chat, mail, purchase data stay within stated purposes. | Publish a purpose map; block unrelated reuse without a new basis. |
| Cross-border transfer | Servers in Singapore; Google Cloud and Unity process data; Play Billing processes purchases. | Processor terms, regions and the legal transfer basis are not confirmed. | Document provider contracts, regions, safeguards and transfer disclosures before launch. |
| Retention | Chat 90 days; analytics 13 months; account deletion has a 30-day grace period. | Retention for account, device, gameplay, crash, consent and purchase records not stated; purge verification and accounting exceptions unconfirmed. | Publish a full retention schedule; verify deletion jobs and exceptions. |
| Access and correction | Players can export their data. | Correction route, request verification, response time and export coverage not confirmed. | Add an access-and-correction route and document the export contents. |
| Breach notice | The privacy page promises notice to the regulator/players when required. | No incident process evidenced (detection, assessment, regulator and player notice, timing). | Write an incident plan with jurisdiction-specific assessment, contacts and deadlines. |
| Children and minors | 13+ age gate; under-13: no chat, Guild chat, friends or purchases; 13-17: chat with the safety filter, no private messages. | Parent/guardian handling, age-verification assurance and under-18 limits not confirmed. | Document the age policy; keep failing closed for under-13. |
| Marketing consent | None implemented. | Opt-in record and unsubscribe not evidenced (no marketing is sent). | Keep marketing consent separate, recorded, with a clear opt-out, if marketing is ever added. |

## 2. Support reply macros (machine translated; native review pending)

Cases: REFUND VIA GOOGLE PLAY, ACCOUNT DELETION, BUG REPORT, PURCHASE NOT DELIVERED, CHAT REPORT, UNDER-13 CONTACT.
Rules in every macro: ask for order ID / product ID / date / account ID / device / app version; never ask for passwords, card numbers or tokens; promise no outcome or timing.

### English

REFUND VIA GOOGLE PLAY: Google Play handles refunds. Please use Google Play's purchase or refund flow. Send the order ID, product ID, purchase date, account ID, device model and app version. Do not send passwords, card numbers or access tokens. We cannot promise the refund outcome.

ACCOUNT DELETION: Request deletion in the app. The request has a 30-day grace period. Contact support during that period if you want to cancel it. Include your account ID. You may also request an available data export. Do not send passwords or tokens.

BUG REPORT: Please send the exact steps, expected result, actual result, device model, Android version, app version, language, network state and screenshots if helpful. Do not include passwords, payment details or access tokens.

PURCHASE NOT DELIVERED: Please do not purchase again yet. Confirm the purchase is completed in Google Play and restart while online. Send your account ID, order ID, product ID, purchase date, device and app version. Hide payment details in screenshots. We cannot promise an outcome.

CHAT REPORT: Use the in-app report control when available. Send your account ID, screen, approximate time and message reference. Include only necessary evidence. We will review the report through the safety process; no outcome or timing is promised.

UNDER-13 CONTACT: If you are under 13, do not use chat or purchases. Ask a parent or guardian to contact support or privacy. Include only the account ID and issue. Do not send passwords or payment details.

### Bahasa Malaysia

BAYAR BALIK MELALUI GOOGLE PLAY: Google Play menguruskan bayaran balik. Gunakan aliran pembelian atau bayaran balik Google Play. Hantar ID pesanan, ID produk, tarikh pembelian, ID akaun, model peranti dan versi aplikasi. Jangan hantar kata laluan, nombor kad atau token akses. Kami tidak menjanjikan keputusan bayaran balik.

PEMADAMAN AKAUN: Minta pemadaman dalam aplikasi. Permintaan mempunyai tempoh ihsan 30 hari. Hubungi sokongan dalam tempoh itu jika mahu membatalkannya. Sertakan ID akaun. Anda juga boleh meminta eksport data yang tersedia. Jangan hantar kata laluan atau token.

LAPORAN BUG: Hantar langkah tepat, keputusan dijangka, keputusan sebenar, model peranti, versi Android, versi aplikasi, bahasa, keadaan rangkaian dan tangkapan skrin jika perlu. Jangan sertakan kata laluan, butiran pembayaran atau token akses.

PEMBELIAN TIDAK DITERIMA: Jangan buat pembelian semula dahulu. Pastikan Google Play menunjukkan pembelian selesai dan mulakan semula ketika dalam talian. Hantar ID akaun, ID pesanan, ID produk, tarikh, peranti dan versi aplikasi. Sembunyikan butiran pembayaran. Kami tidak menjanjikan keputusan.

LAPORAN SEMBANG: Gunakan kawalan laporan dalam aplikasi jika tersedia. Hantar ID akaun, skrin, anggaran masa dan rujukan mesej. Sertakan bukti yang perlu sahaja. Kami akan menyemak laporan; tiada keputusan atau masa dijanjikan.

HUBUNGAN BAWAH 13 TAHUN: Jika anda bawah 13 tahun, jangan gunakan sembang atau pembelian. Minta ibu bapa atau penjaga menghubungi sokongan atau privasi. Sertakan ID akaun dan isu sahaja. Jangan hantar kata laluan atau butiran pembayaran.

### 简体中文

通过 Google Play 退款：退款由 Google Play 处理。请使用 Google Play 的购买或退款流程。请提供订单号、商品 ID、购买日期、账号 ID、设备型号和应用版本。不要发送密码、银行卡号或访问令牌。我们无法承诺退款结果。

删除账号：请在应用内提交删除请求。请求有 30 天宽限期。如需取消，请在期限内联系支持。请提供账号 ID。你也可以申请可用的数据导出。不要发送密码或令牌。

错误报告：请提供准确步骤、预期结果、实际结果、设备型号、Android 版本、应用版本、语言、网络状态，以及必要的截图。不要提供密码、付款信息或访问令牌。

购买未到账：请先不要重复购买。确认 Google Play 显示购买已完成，并在联网时重新启动。请提供账号 ID、订单号、商品 ID、购买日期、设备和应用版本。截图请隐藏付款信息。我们无法承诺处理结果。

聊天举报：如可用，请使用应用内举报功能。请提供账号 ID、所在页面、大致时间和消息参考。只提供必要证据。我们会按安全流程审核，不承诺结果或处理时间。

未满 13 岁联系：如果你未满 13 岁，请不要使用聊天或购买功能。请让家长或监护人联系支持或隐私团队。只提供账号 ID 和问题。不要发送密码或付款信息。

### Bahasa Indonesia

PENGEMBALIAN DANA GOOGLE PLAY: Google Play menangani pengembalian dana. Gunakan alur pembelian atau pengembalian dana Google Play. Kirim ID pesanan, ID produk, tanggal pembelian, ID akun, model perangkat, dan versi aplikasi. Jangan kirim kata sandi, nomor kartu, atau token akses. Kami tidak menjanjikan hasil.

PENGHAPUSAN AKUN: Ajukan penghapusan di dalam aplikasi. Permintaan memiliki masa tenggang 30 hari. Hubungi dukungan selama masa itu jika ingin membatalkannya. Sertakan ID akun. Anda juga dapat meminta ekspor data yang tersedia. Jangan kirim kata sandi atau token.

LAPORAN BUG: Kirim langkah lengkap, hasil yang diharapkan, hasil sebenarnya, model perangkat, versi Android, versi aplikasi, bahasa, kondisi jaringan, dan tangkapan layar bila perlu. Jangan sertakan kata sandi, detail pembayaran, atau token akses.

PEMBELIAN BELUM DITERIMA: Jangan membeli ulang dulu. Pastikan Google Play menunjukkan pembelian selesai dan mulai ulang saat online. Kirim ID akun, ID pesanan, ID produk, tanggal pembelian, perangkat, dan versi aplikasi. Sembunyikan detail pembayaran. Kami tidak menjanjikan hasil.

LAPORAN CHAT: Gunakan fitur laporan dalam aplikasi jika tersedia. Kirim ID akun, layar, perkiraan waktu, dan referensi pesan. Sertakan bukti yang diperlukan saja. Kami akan meninjau laporan melalui proses keamanan; hasil atau waktu tidak dijanjikan.

KONTAK DI BAWAH 13 TAHUN: Jika Anda berusia di bawah 13 tahun, jangan gunakan chat atau pembelian. Minta orang tua atau wali menghubungi dukungan atau privasi. Sertakan ID akun dan masalah saja. Jangan kirim kata sandi atau detail pembayaran.

### ไทย

ขอเงินคืนผ่าน Google Play: Google Play เป็นผู้ดำเนินการคืนเงิน โปรดใช้ขั้นตอนการซื้อหรือคืนเงินของ Google Play ส่งรหัสคำสั่งซื้อ รหัสสินค้า วันที่ซื้อ รหัสบัญชี รุ่นอุปกรณ์ และเวอร์ชันแอป ห้ามส่งรหัสผ่าน เลขบัตร หรือโทเคนการเข้าถึง เราไม่รับประกันผลการคืนเงิน

ลบบัญชี: ส่งคำขอลบบัญชีในแอป คำขอมีระยะผ่อนผัน 30 วัน หากต้องการยกเลิก โปรดติดต่อฝ่ายช่วยเหลือภายในช่วงนี้ ระบุรหัสบัญชี คุณอาจขอส่งออกข้อมูลที่มีได้ ห้ามส่งรหัสผ่านหรือโทเคน

รายงานข้อผิดพลาด: ส่งขั้นตอนที่ทำ ผลลัพธ์ที่คาดหวัง ผลลัพธ์จริง รุ่นอุปกรณ์ เวอร์ชัน Android เวอร์ชันแอป ภาษา สถานะเครือข่าย และภาพหน้าจอเมื่อจำเป็น ห้ามส่งรหัสผ่าน ข้อมูลชำระเงิน หรือโทเคน

ซื้อแล้วไม่ได้รับ: อย่าเพิ่งซื้อซ้ำ ตรวจสอบว่า Google Play แสดงว่าซื้อเสร็จแล้ว และเริ่มแอปใหม่ขณะออนไลน์ ส่งรหัสบัญชี รหัสคำสั่งซื้อ รหัสสินค้า วันที่ซื้อ อุปกรณ์ และเวอร์ชันแอป ปิดบังข้อมูลชำระเงินในภาพ เราไม่รับประกันผลลัพธ์

รายงานแชต: ใช้ปุ่มรายงานในแอปเมื่อมีให้ใช้ ส่งรหัสบัญชี หน้าจอ เวลาคร่าว ๆ และข้อมูลอ้างอิงข้อความ ส่งเฉพาะหลักฐานที่จำเป็น เราจะตรวจสอบตามกระบวนการความปลอดภัย ไม่รับประกันผลหรือเวลา

ติดต่อกรณีอายุต่ำกว่า 13 ปี: หากอายุต่ำกว่า 13 ปี ห้ามใช้แชตหรือการซื้อ ขอให้ผู้ปกครองติดต่อฝ่ายช่วยเหลือหรือฝ่ายความเป็นส่วนตัว ระบุเฉพาะรหัสบัญชีและปัญหา ห้ามส่งรหัสผ่านหรือข้อมูลชำระเงิน

### Tiếng Việt

HOÀN TIỀN QUA GOOGLE PLAY: Google Play xử lý việc hoàn tiền. Vui lòng dùng quy trình mua hàng hoặc hoàn tiền của Google Play. Gửi mã đơn hàng, mã sản phẩm, ngày mua, ID tài khoản, mẫu thiết bị và phiên bản ứng dụng. Không gửi mật khẩu, số thẻ hoặc mã truy cập. Chúng tôi không hứa về kết quả hoàn tiền.

XÓA TÀI KHOẢN: Gửi yêu cầu xóa trong ứng dụng. Yêu cầu có thời gian gia hạn 30 ngày. Liên hệ hỗ trợ trong thời gian này nếu muốn hủy. Gửi ID tài khoản. Bạn cũng có thể yêu cầu xuất dữ liệu hiện có. Không gửi mật khẩu hoặc mã truy cập.

BÁO LỖI: Gửi các bước chính xác, kết quả mong đợi, kết quả thực tế, mẫu thiết bị, phiên bản Android, phiên bản ứng dụng, ngôn ngữ, trạng thái mạng và ảnh chụp nếu cần. Không gửi mật khẩu, thông tin thanh toán hoặc mã truy cập.

MUA HÀNG CHƯA NHẬN: Đừng mua lại ngay. Kiểm tra Google Play hiển thị giao dịch đã hoàn tất và khởi động lại khi trực tuyến. Gửi ID tài khoản, mã đơn hàng, mã sản phẩm, ngày mua, thiết bị và phiên bản ứng dụng. Che thông tin thanh toán trong ảnh. Chúng tôi không hứa về kết quả.

BÁO CÁO CHAT: Dùng chức năng báo cáo trong ứng dụng nếu có. Gửi ID tài khoản, màn hình, thời gian gần đúng và thông tin tham chiếu tin nhắn. Chỉ gửi bằng chứng cần thiết. Chúng tôi sẽ xem xét theo quy trình an toàn; không hứa về kết quả hoặc thời gian.

LIÊN HỆ KHI DƯỚI 13 TUỔI: Nếu dưới 13 tuổi, không dùng chat hoặc mua hàng. Nhờ cha mẹ hoặc người giám hộ liên hệ hỗ trợ hoặc quyền riêng tư. Chỉ gửi ID tài khoản và vấn đề. Không gửi mật khẩu hoặc thông tin thanh toán.
