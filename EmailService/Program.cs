using EmailService.Messaging;
using EmailService.Smtp;

var builder = Host.CreateApplicationBuilder(args);

// Variáveis de ambiente sobrescrevem o appsettings.json
// Ex.: RabbitMq__Host=rabbitmq  /  Smtp__User=xxx
builder.Services.Configure<RabbitMqSettings>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));

builder.Services.AddSingleton<ISmtpSender, SmtpSender>();
builder.Services.AddHostedService<EmailConsumer>();

var host = builder.Build();
host.Run();
