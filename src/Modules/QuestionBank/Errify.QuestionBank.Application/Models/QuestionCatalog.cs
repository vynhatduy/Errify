namespace Errify.QuestionBank.Application.Models;

public sealed record TopicOptionDto(string Code, string NameVi, string NameEn);

public static class QuestionTopicCatalog
{
    public static IReadOnlyList<TopicOptionDto> Topics { get; } =
    [
        new("Daily Office & Workplace", "Công việc & Văn phòng", "Daily Office & Workplace"),
        new("Travel & Transportation", "Du lịch & Giao thông", "Travel & Transportation"),
        new("Daily Life & Routines", "Đời sống & Sinh hoạt hàng ngày", "Daily Life & Routines"),
        new("Education & Academic", "Giáo dục & Học thuật", "Education & Academic"),
        new("Technology & IT", "Công nghệ & CNTT", "Technology & IT"),
        new("Business & Commerce", "Kinh doanh & Thương mại", "Business & Commerce"),
        new("Health & Lifestyle", "Sức khỏe & Lối sống", "Health & Lifestyle"),
        new("Environment & Society", "Môi trường & Xã hội", "Environment & Society"),
        new("Finance & Banking", "Tài chính & Ngân hàng", "Finance & Banking"),
        new("Job Interviews & Career", "Phỏng vấn & Sự nghiệp", "Job Interviews & Career"),
        new("Food & Shopping", "Ẩm thực & Mua sắm", "Food & Shopping"),
        new("Culture & Entertainment", "Văn hóa & Giải trí", "Culture & Entertainment"),
        new("TOEIC Part 5 Practice", "Luyện thi TOEIC Part 5", "TOEIC Part 5 Practice"),
        new("IELTS Grammar Focus", "Trọng tâm Ngữ pháp IELTS", "IELTS Grammar Focus"),
        new("Customer Service", "Chăm sóc khách hàng", "Customer Service"),
        new("Project Management", "Quản lý dự án", "Project Management"),
        new("Media & Communication", "Truyền thông & Giao tiếp", "Media & Communication"),
        new("General English", "Tiếng Anh tổng quát", "General English")
    ];
}
