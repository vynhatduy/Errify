using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application;

public static class DictationErrors
{
    public static readonly Error PackNotFound = new(
        "Dictation.PackNotFound",
        "Không tìm thấy bộ bài nghe được yêu cầu.");

    public static readonly Error ItemNotFound = new(
        "Dictation.ItemNotFound",
        "Không tìm thấy đoạn nghe được yêu cầu.");

    public static readonly Error AudioFileMissing = new(
        "Dictation.AudioFileMissing",
        "Tệp âm thanh của đoạn nghe không tồn tại trên hệ thống.");

    public static readonly Error EmptyZipFile = new(
        "Dictation.EmptyZipFile",
        "Tệp ZIP tải lên bị trống hoặc không hợp lệ.");

    public static readonly Error ZipTooLarge = new(
        "Dictation.ZipTooLarge",
        "Tệp ZIP vượt quá dung lượng tối đa cho phép (50 MB).");

    public static readonly Error InvalidTitle = new(
        "Dictation.InvalidTitle",
        "Vui lòng nhập tên cho bộ bài nghe.");

    public static readonly Error EmptySubmittedText = new(
        "Dictation.EmptySubmittedText",
        "Vui lòng nhập nội dung bạn đã nghe được trước khi kiểm tra.");

    public static Error InvalidZipFormat(string detail) => new(
        "Dictation.InvalidZipFormat",
        detail);
}
