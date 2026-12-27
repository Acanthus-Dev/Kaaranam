using Kaaranam.TestApp;

// Runs setup A by default. Pass another letter to try it: dotnet run -- C
Setup setup = args is [var name, ..] && Enum.TryParse(name, ignoreCase: true, out Setup parsed) ? parsed : Setup.A;
WebApplication app = TestApplication.Create(new TestAppSettings { Setup = setup });
await app.RunAsync();
