namespace ApexPost.Branch.Services;

public static class ApiBaseAddress
{
    public static Uri Current =>
#if WINDOWS
        new Uri("https://localhost:7001/");
#elif ANDROID
        new Uri("http://10.0.2.2:5001/");
#else
        new Uri("https://localhost:7001/");
#endif
}
