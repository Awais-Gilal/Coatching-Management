namespace CoatchingManagement.Identity;

public static class SecurityQuestions
{
    public static IReadOnlyList<string> All { get; } =
    [
        "What was the name of your first school?",
        "What is the name of the city where you were born?",
        "What was the name of your first pet?",
        "What is your mother's maiden name?",
        "What was your childhood nickname?"
    ];
}
