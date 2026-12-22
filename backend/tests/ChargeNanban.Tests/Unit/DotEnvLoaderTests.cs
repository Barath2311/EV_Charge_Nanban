using ChargeNanban.Api.Configuration;

namespace ChargeNanban.Tests.Unit;

public class DotEnvLoaderTests
{
    [Fact]
    public void LoadIfExists_ParsesValues_IgnoresComments_AndDoesNotOverwriteExistingVars()
    {
        var tempDir = Directory.CreateTempSubdirectory("chargenanban-env-test");
        var existingKey = "CN_TEST_EXISTING_" + Guid.NewGuid().ToString("N");
        var newKey = "CN_TEST_NEW_" + Guid.NewGuid().ToString("N");
        var quotedKey = "CN_TEST_QUOTED_" + Guid.NewGuid().ToString("N");

        try
        {
            Environment.SetEnvironmentVariable(existingKey, "from-os");
            var envFile = Path.Combine(tempDir.FullName, ".env");
            File.WriteAllText(envFile, $"""
                # Comment line
                {existingKey}=from-file
                {newKey}=hello=world
                {quotedKey}="quoted value"
                """);

            DotEnvLoader.LoadIfExists(tempDir.FullName);

            Assert.Equal("from-os", Environment.GetEnvironmentVariable(existingKey));
            Assert.Equal("hello=world", Environment.GetEnvironmentVariable(newKey));
            Assert.Equal("quoted value", Environment.GetEnvironmentVariable(quotedKey));
        }
        finally
        {
            Environment.SetEnvironmentVariable(existingKey, null);
            Environment.SetEnvironmentVariable(newKey, null);
            Environment.SetEnvironmentVariable(quotedKey, null);
            tempDir.Delete(recursive: true);
        }
    }
}
