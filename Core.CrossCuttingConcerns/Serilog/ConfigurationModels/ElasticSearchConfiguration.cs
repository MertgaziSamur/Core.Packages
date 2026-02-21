namespace Core.CrossCuttingConcerns.Serilog.ConfigurationModels;

public class ElasticSearchConfiguration
{
    public string ConnectionUrl { get; set; }
    public string IndexFormat { get; set; }
    public bool AutoRegisterTemplate { get; set; }

    public ElasticSearchConfiguration()
    {
        ConnectionUrl = string.Empty;
        IndexFormat = string.Empty;
        AutoRegisterTemplate = true;
    }

    public ElasticSearchConfiguration(string connectionUrl, string indexFormat, bool autoRegisterTemplate = true)
    {
        ConnectionUrl = connectionUrl;
        IndexFormat = indexFormat;
        AutoRegisterTemplate = autoRegisterTemplate;
    }
}

