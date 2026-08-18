using CollectionMediaProcessor.Application.Configuration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class MediaProcessingOptionsTests
{
    [Fact]
    public void Defaults_MatchSpecSection42()
    {
        var options = new MediaProcessingOptions();

        Assert.Equal(3, options.DefaultImageDurationSeconds);
    }

    [Fact]
    public void Binds_FromConfigurationSection()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{MediaProcessingOptions.SectionName}:MaxBatchImages"] = "50",
                [$"{MediaProcessingOptions.SectionName}:DefaultImageDurationSeconds"] = "4",
            })
            .Build();

        var options = new MediaProcessingOptions();
        configuration.GetSection(MediaProcessingOptions.SectionName).Bind(options);

        Assert.Equal(50, options.MaxBatchImages);
        Assert.Equal(4, options.DefaultImageDurationSeconds);
    }
}
