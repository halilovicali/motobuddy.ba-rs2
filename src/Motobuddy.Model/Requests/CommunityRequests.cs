using System.ComponentModel.DataAnnotations;

namespace Motobuddy.Model.Requests;

public record CommentRequest([Required, StringLength(1000)] string Text);
public record MessageRequest([Required, StringLength(2000)] string Text);
public record MessageReportRequest([Required, StringLength(500)] string Reason);
