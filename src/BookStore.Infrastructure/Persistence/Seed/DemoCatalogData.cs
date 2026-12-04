using BookStore.Domain.Coupons;

namespace BookStore.Infrastructure.Persistence.Seed;

internal static partial class DemoCatalogData
{
    internal sealed record CategorySeed(string Name, string Slug, string? ParentSlug);

    internal sealed record AuthorSeed(string Name, string Bio);

    internal sealed record BookSeed(
        string Title,
        string Slug,
        string Isbn,
        string Description,
        decimal Price,
        decimal? DiscountPrice,
        int Stock,
        int PublishedYear,
        int Pages,
        string CategorySlug,
        string PublisherName,
        IReadOnlyList<string> AuthorNames);

    internal sealed record CouponSeed(
        string Code,
        CouponType Type,
        decimal Value,
        decimal MinOrderAmount,
        decimal? MaxDiscountAmount,
        int? UsageLimit,
        int PerUserLimit);

    public static readonly IReadOnlyList<CategorySeed> Categories =
    [
        new("Công nghệ thông tin", "cong-nghe-thong-tin", null),
        new("Kinh tế & Quản trị", "kinh-te-quan-tri", null),
        new("Văn học", "van-hoc", null),
        new("Kỹ năng sống", "ky-nang-song", null),
        new("Lập trình & Phần mềm", "lap-trinh-phan-mem", "cong-nghe-thong-tin"),
        new("Dữ liệu & Hệ thống", "du-lieu-he-thong", "cong-nghe-thong-tin"),
        new("Khởi nghiệp & Tài chính", "khoi-nghiep-tai-chinh", "kinh-te-quan-tri"),
        new("Tiểu thuyết", "tieu-thuyet", "van-hoc"),
    ];

    public static readonly IReadOnlyList<AuthorSeed> Authors =
    [
        new("Robert C. Martin", "Tác giả các sách kinh điển về Clean Code và kiến trúc phần mềm."),
        new("Martin Kleppmann", "Nhà nghiên cứu hệ thống phân tán, tác giả Designing Data-Intensive Applications."),
        new("Eric Evans", "Người khởi xướng Domain-Driven Design."),
        new("Andrew Hunt", "Đồng tác giả The Pragmatic Programmer."),
        new("David Thomas", "Đồng tác giả The Pragmatic Programmer."),
        new("Nguyễn Nhật Ánh", "Nhà văn Việt Nam nổi tiếng với các tác phẩm tuổi học trò."),
        new("Nam Cao", "Nhà văn hiện thực xuất sắc của văn học Việt Nam."),
        new("Tô Hoài", "Tác giả Dế Mèn phiêu lưu ký."),
        new("Daniel Kahneman", "Nhà tâm lý học đoạt giải Nobel Kinh tế."),
        new("James Clear", "Tác giả sách Atomic Habits về xây dựng thói quen."),
        new("Morgan Housel", "Tác giả The Psychology of Money."),
        new("Yuval Noah Harari", "Sử gia và tác giả bộ sách Sapiens."),
    ];

    public static readonly IReadOnlyList<string> Publishers =
    [
        "NXB Trẻ",
        "NXB Kim Đồng",
        "NXB Tổng Hợp TP.HCM",
        "NXB Lao Động",
        "O'Reilly Media",
    ];

    public static readonly IReadOnlyList<BookSeed> Books =
    [
        new("Clean Code", "clean-code", "9780132350884", "Hướng dẫn thực hành viết mã sạch, dễ đọc và dễ bảo trì.", 320_000m, 275_000m, 35, 2008, 464, "lap-trinh-phan-mem", "O'Reilly Media", ["Robert C. Martin"]),
        new("Clean Architecture", "clean-architecture", "9780134494166", "Nguyên lý tổ chức kiến trúc phần mềm tách biệt nghiệp vụ và hạ tầng.", 350_000m, 299_000m, 28, 2017, 432, "lap-trinh-phan-mem", "O'Reilly Media", ["Robert C. Martin"]),
        new("The Clean Coder", "the-clean-coder", "9780137081073", "Quy tắc ứng xử nghề nghiệp cho lập trình viên chuyên nghiệp.", 290_000m, null, 20, 2011, 256, "lap-trinh-phan-mem", "O'Reilly Media", ["Robert C. Martin"]),
        new("Agile Software Development", "agile-software-development", "9780135974445", "Nguyên tắc SOLID, mẫu thiết kế và thực hành Agile.", 410_000m, 369_000m, 14, 2002, 552, "lap-trinh-phan-mem", "O'Reilly Media", ["Robert C. Martin"]),
        new("Designing Data-Intensive Applications", "designing-data-intensive-applications", "9781449373320", "Kiến trúc hệ thống dữ liệu tin cậy, mở rộng và dễ bảo trì.", 490_000m, 440_000m, 22, 2017, 616, "du-lieu-he-thong", "O'Reilly Media", ["Martin Kleppmann"]),
        new("Domain-Driven Design", "domain-driven-design", "9780321125217", "Mô hình hóa miền nghiệp vụ phức tạp trong thiết kế phần mềm.", 460_000m, null, 16, 2003, 560, "lap-trinh-phan-mem", "O'Reilly Media", ["Eric Evans"]),
        new("Domain-Driven Design Reference", "domain-driven-design-reference", "9781457501197", "Tài liệu tóm tắt các mẫu và định nghĩa cốt lõi của DDD.", 210_000m, 185_000m, 18, 2015, 80, "lap-trinh-phan-mem", "O'Reilly Media", ["Eric Evans"]),
        new("The Pragmatic Programmer", "the-pragmatic-programmer", "9780135957059", "Hành trang tư duy thực dụng cho kỹ sư phần mềm hiện đại.", 380_000m, 335_000m, 30, 2019, 352, "lap-trinh-phan-mem", "O'Reilly Media", ["Andrew Hunt", "David Thomas"]),
        new("Pragmatic Thinking and Learning", "pragmatic-thinking-and-learning", "9781934356050", "Cách học hiệu quả và nâng cao tư duy kỹ thuật.", 280_000m, null, 15, 2008, 288, "cong-nghe-thong-tin", "O'Reilly Media", ["Andrew Hunt"]),
        new("Programming Elixir", "programming-elixir", "9781680502992", "Lập trình hàm và đồng thời với ngôn ngữ Elixir.", 310_000m, null, 12, 2018, 398, "lap-trinh-phan-mem", "O'Reilly Media", ["David Thomas"]),
        new("Programming Ruby", "programming-ruby", "9781937785499", "Tài liệu nền tảng về ngôn ngữ lập trình Ruby.", 340_000m, 295_000m, 9, 2013, 864, "lap-trinh-phan-mem", "O'Reilly Media", ["Andrew Hunt", "David Thomas"]),
        new("Mắt Biếc", "mat-biec", "9786041098761", "Câu chuyện tình đơn phương nhẹ nhàng gắn với ký ức làng Đo Đo.", 110_000m, 89_000m, 50, 2019, 300, "tieu-thuyet", "NXB Trẻ", ["Nguyễn Nhật Ánh"]),
        new("Cho Tôi Xin Một Vé Đi Tuổi Thơ", "cho-toi-xin-mot-ve-di-tuoi-tho", "9786041098778", "Hồi ức hồn nhiên nhìn thế giới người lớn qua lăng kính trẻ thơ.", 95_000m, 79_000m, 60, 2020, 208, "tieu-thuyet", "NXB Trẻ", ["Nguyễn Nhật Ánh"]),
        new("Tôi Thấy Hoa Vàng Trên Cỏ Xanh", "toi-thay-hoa-vang-tren-co-xanh", "9786041098785", "Những trang viết trong trẻo về tình anh em và tuổi thơ miền quê.", 125_000m, 105_000m, 45, 2018, 376, "tieu-thuyet", "NXB Trẻ", ["Nguyễn Nhật Ánh"]),
        new("Cô Gái Đến Từ Hôm Qua", "co-gai-den-tu-hom-qua", "9786041098792", "Tác phẩm lãng mạn học đường giàu chất thơ.", 90_000m, null, 40, 2017, 232, "tieu-thuyet", "NXB Trẻ", ["Nguyễn Nhật Ánh"]),
        new("Kính Vạn Hoa - Tập 1", "kinh-van-hoa-tap-1", "9786042180016", "Những chuyến phiêu lưu học trò của Quý Ròm, Tiểu Long và Hạnh.", 115_000m, 98_000m, 32, 2021, 320, "van-hoc", "NXB Kim Đồng", ["Nguyễn Nhật Ánh"]),
        new("Chí Phèo", "chi-pheo", "9786042180023", "Tuyển tập truyện ngắn hiện thực đặc sắc trước năm 1945.", 75_000m, null, 55, 2020, 240, "van-hoc", "NXB Kim Đồng", ["Nam Cao"]),
        new("Lão Hạc", "lao-hac", "9786042180030", "Tập truyện ngắn giàu giá trị nhân đạo về người nông dân.", 72_000m, 60_000m, 48, 2021, 210, "van-hoc", "NXB Kim Đồng", ["Nam Cao"]),
        new("Sống Mòn", "song-mon", "9786042180047", "Tiểu thuyết tâm lý sâu sắc về người trí thức nghèo.", 98_000m, null, 25, 2019, 312, "tieu-thuyet", "NXB Trẻ", ["Nam Cao"]),
        new("Dế Mèn Phiêu Lưu Ký", "de-men-phieu-luu-ky", "9786042180054", "Hành trình trưởng thành qua muôn loài của chú Dế Mèn.", 85_000m, 68_000m, 70, 2022, 196, "van-hoc", "NXB Kim Đồng", ["Tô Hoài"]),
        new("Vợ Chồng A Phủ", "vo-chong-a-phu", "9786042180061", "Tuyển tập truyện Tây Bắc đậm đà bản sắc miền núi.", 88_000m, null, 30, 2020, 224, "van-hoc", "NXB Kim Đồng", ["Tô Hoài"]),
        new("Tư Duy Nhanh Và Chậm", "tu-duy-nhanh-va-cham", "9786043400014", "Khám phá hai hệ thống tư duy chi phối mọi quyết định của con người.", 259_000m, 215_000m, 42, 2021, 612, "ky-nang-song", "NXB Tổng Hợp TP.HCM", ["Daniel Kahneman"]),
        new("Noise - Nhiễu", "noise-nhieu", "9786043400021", "Phân tích sai số ngẫu nhiên trong các phán đoán chuyên môn.", 279_000m, 239_000m, 19, 2022, 540, "kinh-te-quan-tri", "NXB Tổng Hợp TP.HCM", ["Daniel Kahneman"]),
        new("Thói Quen Nguyên Tử", "thoi-quen-nguyen-tu", "9786043400038", "Phương pháp xây dựng thói quen tốt từ những thay đổi 1% mỗi ngày.", 189_000m, 149_000m, 80, 2023, 368, "ky-nang-song", "NXB Lao Động", ["James Clear"]),
        new("Sổ Tay Thói Quen Thực Hành", "so-tay-thoi-quen-thuc-hanh", "9786043400045", "Bài tập theo dõi và củng cố thói quen hàng tuần.", 120_000m, null, 26, 2023, 192, "ky-nang-song", "NXB Lao Động", ["James Clear"]),
        new("Tâm Lý Học Về Tiền", "tam-ly-hoc-ve-tien", "9786043400052", "19 câu chuyện về hành vi và tư duy quyết định thành công tài chính.", 189_000m, 155_000m, 65, 2022, 384, "khoi-nghiep-tai-chinh", "NXB Lao Động", ["Morgan Housel"]),
        new("Same As Ever", "same-as-ever", "9786043400069", "Những quy luật tâm lý bất biến qua các chu kỳ kinh tế.", 195_000m, 165_000m, 24, 2024, 290, "khoi-nghiep-tai-chinh", "NXB Lao Động", ["Morgan Housel"]),
        new("Sapiens: Lược Sử Loài Người", "sapiens-luoc-su-loai-nguoi", "9786043400076", "Bức tranh toàn cảnh về hành trình tiến hóa của loài Homo sapiens.", 299_000m, 249_000m, 50, 2021, 560, "ky-nang-song", "NXB Tổng Hợp TP.HCM", ["Yuval Noah Harari"]),
        new("Homo Deus: Lược Sử Tương Lai", "homo-deus-luoc-su-tuong-lai", "9786043400083", "Dự phóng tương lai nhân loại trước làn sóng công nghệ sinh học và AI.", 310_000m, 265_000m, 34, 2021, 520, "cong-nghe-thong-tin", "NXB Tổng Hợp TP.HCM", ["Yuval Noah Harari"]),
        new("21 Bài Học Cho Thế Kỷ 21", "21-bai-hoc-cho-the-ky-21", "9786043400090", "Những vấn đề cấp bách về công việc, sự thật và tự do trong kỷ nguyên số.", 275_000m, null, 27, 2022, 464, "ky-nang-song", "NXB Tổng Hợp TP.HCM", ["Yuval Noah Harari"]),
        new("Nexus: Lược Sử Mạng Lưới Thông Tin", "nexus-luoc-su-mang-luoi-thong-tin", "9786043400106", "Cách dòng chảy thông tin định hình xã hội từ thời cổ đại đến AI.", 330_000m, 289_000m, 4, 2024, 580, "du-lieu-he-thong", "NXB Tổng Hợp TP.HCM", ["Yuval Noah Harari"]),
        new("Hệ Thống Phân Tán Thực Chiến", "he-thong-phan-tan-thuc-chien", "9786043400113", "Tổng hợp kinh nghiệm vận hành hệ thống lưu trữ và xử lý quy mô lớn.", 360_000m, null, 3, 2024, 410, "du-lieu-he-thong", "NXB Trẻ", ["Martin Kleppmann", "Eric Evans"]),
    ];

    public static readonly IReadOnlyList<CouponSeed> Coupons =
    [
        new("WELCOME10", CouponType.Percent, 10m, 100_000m, 50_000m, null, 1),
        new("BOOK20K", CouponType.FixedAmount, 20_000m, 150_000m, null, 200, 2),
        new("VIP25", CouponType.Percent, 25m, 300_000m, 100_000m, 50, 1),
    ];
}
