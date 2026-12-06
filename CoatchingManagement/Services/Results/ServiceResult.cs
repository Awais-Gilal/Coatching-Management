namespace CoatchingManagement.Services.Results
{
    public class ServiceResult<T>
    {
        public bool Success { get; set; } = true;
        public string Message { get; set; } = string.Empty;
        public T? Data { get; set; }
        public Dictionary<string, List<string>> Errors { get; set; } = new();

        public void AddError(string key, string errorMessage)
        {
            Success = false;
            if (Errors.ContainsKey(key))
            {
                Errors[key].Add(errorMessage);
            }
            else
            {
                Errors.Add(key, new List<string> { errorMessage });
            }
        }

        public static ServiceResult<T> Ok(T data, string message = "") =>
            new() { Success = true, Data = data, Message = message };

        public static ServiceResult<T> Fail(string message = "") =>
            //new() { Success = false, Message = message, Errors.Add("NUll",new List<string> { "error"})};
            new()
            {
                Success = false,
                Message = message
            };
    }
}
