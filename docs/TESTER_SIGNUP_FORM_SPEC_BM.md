# Borang pendaftaran penguji: versi Bahasa Malaysia (ST-MARKET-04, MT-131)

Terjemahan oleh ST, disimpan mengikut susunan `docs/TESTER_SIGNUP_FORM_SPEC.md` (English). Tetapan borang (Collect email addresses: off, Limit to 1 response: off, jawapan ke Google Sheet yang hanya pemilik boleh buka) sama seperti dalam spec English. Status: terjemahan ST, **semakan penutur asli belum dibuat**. Pemilik memutuskan sama ada menyiarkan sebelum semakan; lihat "Sisihan daripada English" di bawah.

## Tajuk

**Myriad of Dragons: Pendaftaran Ujian Tertutup Android**

## Penerangan (tampal dalam Form description)

```
Myriad of Dragons ialah permainan kad mudah alih fantasi gelap oleh Bridged. Kami menjalankan ujian tertutup di Google Play untuk telefon Android dan memerlukan penguji yang boleh mengekalkan pemasangan permainan serta menyertai ujian selama 14 hari berturut-turut.

Untuk menyertai, berikan alamat Gmail yang digunakan pada telefon Android anda, model telefon, versi Android dan negara anda. Kami akan menambah alamat Gmail anda ke senarai penguji Google Play, kemudian menghantar pautan penyertaan.

Pembelian tidak diperlukan. Tiada ganjaran dijanjikan. Anda boleh meninggalkan ujian pada bila-bila masa. Jangan hantar kata laluan, nombor kad pembayaran atau token pengesahan.

Sila baca nota privasi sebelum menghantar borang.
```

## Medan (susunan sama seperti English)

| # | Label medan | Jenis | Wajib | Teks bantuan | Pengesahan |
|---|---|---|---|---|---|
| 1 | Alamat Gmail yang digunakan pada telefon Android anda | Jawapan pendek | Ya | Gunakan akaun Google yang dilog masuk ke Google Play pada telefon yang akan digunakan untuk ujian. Alamat mesti berakhir dengan @gmail.com atau merupakan alamat Google Workspace yang boleh digunakan untuk log masuk ke Play. | Teks > Alamat e-mel (Text > Email address) |
| 2 | Model telefon | Jawapan pendek | Ya | Contoh: Samsung Galaxy A54, Xiaomi Redmi Note 12. Tetapan > Tentang telefon. | tiada |
| 3 | Versi Android | Jawapan pendek | Ya | Contoh: 13 atau 14. Tetapan > Tentang telefon > Versi Android. Permainan memerlukan Android 8 atau lebih baharu. | tiada |
| 4 | Negara | Dropdown | Ya | Negara tempat anda biasanya menggunakan telefon ini. Pilihan: Malaysia; Singapura; Lain-lain (sila nyatakan di bawah) | tiada |
| 4b | Jika memilih Lain-lain, negara mana? | Jawapan pendek | Tidak | (dipaparkan hanya apabila "Lain-lain") | tiada |
| 5 | Saya bersetuju bahawa Bridged boleh menghubungi saya di alamat Gmail di atas tentang ujian ini dan menyimpan jawapan borang ini sepanjang tempoh ujian. | Kotak semak: "Saya bersetuju" | Ya | Anda boleh meminta kami memadamkan jawapan anda pada bila-bila masa: privacy@thebridged.co | Borang tidak boleh dihantar tanpa tanda |

## Mesej pengesahan

```
Terima kasih. Kami akan menambah alamat Gmail anda ke senarai penguji Google Play dan menghantar pautan penyertaan. Proses ini mungkin mengambil masa satu atau dua hari. Pembelian tidak diperlukan dan tiada ganjaran dijanjikan.
```

## Nota privasi (tampal di hujung borang, sebelum butang hantar)

```
Bridged Pte Ltd (24 Bukit Batok Street 52 #14-02, Singapore 655290) mengumpul alamat Gmail, model telefon, versi Android dan negara anda melalui borang ini. Maklumat ini digunakan hanya untuk menambah anda ke senarai penguji tertutup Google Play, menyemak sama ada telefon anda boleh menjalankan permainan dan menghubungi anda tentang ujian.

Jawapan anda disimpan dalam Google Sheet yang hanya boleh dibuka oleh pasukan Bridged. Google memproses borang ini sebagai penyedia perkhidmatan kami. Kami tidak menjual jawapan anda atau menggunakannya untuk pengiklanan.

Kami menyimpan jawapan anda selama 90 hari selepas ujian tertutup tamat, kemudian memadamkannya. Anda boleh meminta untuk melihat, membetulkan atau memadamkan jawapan anda pada bila-bila masa dengan menulis kepada privacy@thebridged.co.

Jangan masukkan kata laluan, nombor kad pembayaran atau maklumat sulit lain dalam mana-mana jawapan.
```

## Semakan terhadap English (MT-131)

Disemak perkara demi perkara terhadap `docs/TESTER_SIGNUP_FORM_SPEC.md`:

| Semakan | Keputusan |
|---|---|
| Semua medan ada (1, 2, 3, 4, 4b, 5) dan teks bantuan setiap satu | Ya |
| "Pembelian tidak diperlukan. Tiada ganjaran dijanjikan." dalam penerangan dan mesej pengesahan | Ya, kedua-duanya |
| Tiada ganjaran atau janji baharu ditambah | Ya, tiada |
| Nama syarikat dan alamat tepat: Bridged Pte Ltd (24 Bukit Batok Street 52 #14-02, Singapore 655290) | Tepat |
| Kedua-dua e-mel: privacy@thebridged.co (teks bantuan medan 5 dan nota privasi) | Tepat. support@thebridged.co tidak muncul dalam spec English juga, jadi tiada kehilangan |
| Pengekalan 90 hari selepas ujian tertutup tamat, kemudian dipadam | Dikekalkan |
| Android 8 atau lebih baharu | Dikekalkan |
| Jangan hantar kata laluan, kad pembayaran, token / rahsia | Dikekalkan (penerangan dan nota privasi) |
| Google memproses sebagai penyedia perkhidmatan; tidak dijual; tiada pengiklanan | Dikekalkan |

### Sisihan daripada English (senarai penuh)

1. **"pautan pendaftaran" ialah istilah yang berbeza.** English: "opt-in link". Kit rekrut BM (`docs/TESTER_RECRUITMENT_KIT_2026-10-22.md`) menggunakan **"pautan penyertaan"**. ST menulis "pautan pendaftaran" (penerangan dan mesej pengesahan). Atas arahan pemilik (MT-132/MT-133) kedua-dua tempat telah ditukar kepada "pautan penyertaan" dalam fail ini, supaya istilah sama dengan kit rekrut.
2. **Penerangan ditulis sebagai satu blok oleh ST.** Dalam fail ini saya membahagikannya kepada empat perenggan yang sama seperti English (tiada perkataan diubah). Isi sama.
3. **Nota privasi dipecahkan kepada empat perenggan** (English: satu perenggan). Tiada perkataan hilang.
4. **Pilihan negara:** "Singapura" dan "Lain-lain (sila nyatakan di bawah)" menggantikan "Singapore" dan "Other". Pilihan dropdown dalam Google Forms: gunakan "Lain-lain" sebagai pilihan biasa, kerana medan 4b yang menerangkannya wujud berasingan.
5. **Arahan ke "Settings":** "Tetapan > Tentang telefon" (menu telefon dalam BM) menggantikan "Settings > About phone". Betul untuk telefon dalam BM; telefon dalam English akan menunjukkan "Settings".
6. **Pengesahan e-mel:** medan 1 menggunakan jenis "Teks > Alamat e-mel" (Google Forms menunjukkan nama dalam bahasa UI pemilik).
7. **Mel-pautan:** ST menulis `[privacy@thebridged.co](mailto:...)` dalam format Markdown. Dalam borang, tampal alamat biasa `privacy@thebridged.co` sahaja (Google Forms tidak memaparkan Markdown).
8. **Kata "ujian tertutup" ialah istilah ST**; kit rekrut menggunakan "ujian tertutup" juga. Sama.

Tiada sisihan lain ditemui. Perkataan dalam teks tidak diubah suai selain perenggan dan huruf e-mel di atas.

## Perkara untuk pemilik

1. Istilah "pautan penyertaan" sudah digunakan (sisihan 1 diselesaikan).
2. Minta penutur asli menyemak sebelum menyiarkan, atau terima risiko terjemahan yang belum disemak (dokumen lain menanda BM sebagai "native review pending").
3. Pautan borang BM digunakan bersama siaran BM dalam kit rekrut.
