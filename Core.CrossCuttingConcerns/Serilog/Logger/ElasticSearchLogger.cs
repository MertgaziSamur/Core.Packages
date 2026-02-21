using Core.CrossCuttingConcerns.Serilog.ConfigurationModels;
using Core.CrossCuttingConcerns.Serilog.Messages;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Sinks.Elasticsearch;

namespace Core.CrossCuttingConcerns.Serilog.Logger;

public class ElasticSearchLogger : LoggerServiceBase
{
    public ElasticSearchLogger(IConfiguration configuration)
    {
        ElasticSearchConfiguration logConfiguration =
            configuration.GetSection("SeriLogConfigurations:ElasticSearchConfiguration").Get<ElasticSearchConfiguration>()
            ?? throw new Exception(SerilogMessages.NullOptionsMessage);

        ElasticsearchSinkOptions sinkOptions = new(new Uri(logConfiguration.ConnectionUrl))
        {
            AutoRegisterTemplate = logConfiguration.AutoRegisterTemplate,
            IndexFormat = logConfiguration.IndexFormat
        };

        Logger = new LoggerConfiguration()
            .WriteTo.Elasticsearch(sinkOptions)
            .CreateLogger();
    }
}