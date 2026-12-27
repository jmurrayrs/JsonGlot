# JsonGlot

O JsonGlot carrega traduções em JSON para classes e records do C# no ASP.NET Core 11. Você escolhe o nome do tipo e implementa `ITranslateResource`. As propriedades definem as chaves obrigatórias dos arquivos JSON. O middleware do ASP.NET Core escolhe a cultura da requisição.

## Rodar o exemplo

Abra `JsonGlot.slnx` ou execute estes comandos na raiz da solução com o SDK do .NET 11.

```sh
dotnet restore
dotnet build -c Release --no-restore
dotnet run --project tests/JsonGlot.Tests -c Release --no-build
dotnet run --project samples/JsonGlot.Api -c Release --no-build
```

Abra [a API local](http://localhost:5180/) ou use `samples/JsonGlot.Api/JsonGlot.Api.http`. No Windows, os exemplos abaixo usam `curl.exe`. No Linux ou macOS, use `curl`.

```powershell
curl.exe -i -H "Accept-Language: pt-BR" http://localhost:5180/
curl.exe -i -H "Accept-Language: en-US" http://localhost:5180/examples/user-not-found
curl.exe -i -H "Accept-Language: de-DE" "http://localhost:5180/examples/invalid-email?email=teste"
curl.exe -i -H "Accept-Language: es-ES" http://localhost:5180/examples/vehicle-not-found
```

| Rota | HTTP | O que conferir |
| --- | --- | --- |
| `/` | 200 | Cultura selecionada e mensagens dos dois contratos |
| `/examples/user-not-found` | 404 | O código `UserNotFound` continua igual em qualquer idioma |
| `/examples/invalid-email?email=teste` | 400 | O valor de `email` substitui `{0}` |
| `/examples/vehicle-not-found` | 404 | O texto vem de uma classe com `private set` |

## Gerar o pacote e instalar em outra API

Para instalar uma versão já publicada no NuGet.org, use `dotnet add package JsonGlot`. Para testar o pacote local antes de publicar, siga os passos abaixo.

Após o build em Release, execute na raiz da solução.

```sh
dotnet pack src/JsonGlot -c Release --no-build --output artifacts
```

O arquivo gerado fica em `artifacts/JsonGlot.1.0.0.nupkg`. Se você já tem o arquivo NuGet, pode usá-lo diretamente. Copie-o para uma pasta chamada `packages` dentro do projeto consumidor. No diretório que contém o `.csproj` da API, execute o comando a seguir.

```sh
dotnet add package JsonGlot --version 1.0.0 --source ./packages
```

Em projetos com outras dependências que ainda precisam ser baixadas, cadastre a pasta como fonte local no NuGet e mantenha as demais fontes. Preserve o arquivo na fonte para futuras restaurações. O projeto de exemplo já referencia a biblioteca pelo código-fonte.

## Usar seu próprio contrato

O contrato abaixo pode chamar-se `CustomerErrors`, `MensagensDoCliente` ou qualquer outro nome válido em C#. A interface serve como restrição da extensão genérica. Injete o tipo concreto.

```csharp
using JsonGlot;

public sealed record CustomerErrors : ITranslateResource
{
    public required string CustomerNotFound { get; init; }

    [FormatArguments(1)]
    public required string InvalidEmail { get; init; }
}
```

Salve as traduções na raiz de conteúdo do projeto web, uma cultura por arquivo.

`Localization/pt-BR.json`

```json
{
  "CustomerNotFound": "Cliente não encontrado.",
  "InvalidEmail": "O e-mail {0} é inválido."
}
```

`Localization/en-US.json`

```json
{
  "CustomerNotFound": "Customer not found.",
  "InvalidEmail": "The email address {0} is invalid."
}
```

No `Program.cs`, registre o contrato antes de construir a aplicação. A configuração de culturas pode vir do `appsettings.json`, como na API de exemplo.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddJsonGlot<CustomerErrors>();

var app = builder.Build();
app.UseRequestLocalization("pt-BR", "en-US");

app.MapGet("/examples/customer-not-found", (CustomerErrors errors) =>
    Results.NotFound(new
    {
        Code = nameof(CustomerErrors.CustomerNotFound),
        Message = errors.CustomerNotFound
    }));

app.Run();
```

Em um controller ou serviço com escopo de requisição, receba `CustomerErrors` no construtor. Para mensagens parametrizadas, use `string.Format(errors.InvalidEmail, email)`.

### Mais de um contrato

O exemplo usa `UserMessages` com `init` na pasta padrão e `VehicleErrors` com `private set` em uma subpasta. Cada pasta contém o conjunto de traduções de um contrato. A leitura ocorre apenas no nível imediato da pasta.

```csharp
builder.Services.AddJsonGlot<UserMessages>();
builder.Services.AddJsonGlot<VehicleErrors>(options =>
{
    options.ResourcesPath = "Localization/Vehicles";
});
```

Em projetos com `Microsoft.NET.Sdk.Web`, este trecho do `.csproj` explicita a cópia dos arquivos de tradução no build e no publish.

```xml
<ItemGroup>
  <Content Update="Localization/**/*.json"
           CopyToOutputDirectory="PreserveNewest"
           CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

## O que acontece quando um arquivo está errado

Se você remover `InvalidEmail` de `Localization/en-US.json` e reiniciar o exemplo, o log indicará o arquivo rejeitado. Para `en-US`, todas as propriedades de `UserMessages` terão `string.Empty`. O texto de `VehicleErrors` em inglês e todas as outras culturas continuarão disponíveis.

| Situação | Comportamento |
| --- | --- |
| Arquivo ausente, ilegível ou JSON inválido | O objeto do contrato fica vazio naquela cultura e o problema gera um aviso |
| Chave faltando, sobrando, repetida ou com capitalização diferente | O arquivo inteiro é rejeitado |
| Valor nulo, vazio, só com espaços ou de outro tipo | O arquivo inteiro é rejeitado |
| Formato inválido em propriedade com `[FormatArguments(1)]` | O arquivo inteiro é rejeitado |
| Idioma solicitado fora da lista do exemplo | O ASP.NET Core usa a cultura padrão, `pt-BR` |
| Tipo sem `ITranslateResource` | O compilador impede o registro |
| Propriedade sem suporte ou tipo registrado duas vezes | O registro sinaliza erro de configuração |

Uma cultura **suportada** com arquivo ausente recebe mensagens vazias. Essa regra é diferente da escolha que o middleware faz quando o cliente solicita uma cultura fora da lista.

## Regras e manutenção

- Use propriedades públicas do tipo `string` com `init` ou `private set`. Também é possível usar um record posicional. O tipo deve permitir a construção de uma instância com todas as strings vazias.
- Mantenha as instâncias imutáveis após a criação. A biblioteca carrega os arquivos na inicialização e reutiliza o objeto por tipo e cultura. Ela resolve a dependência no escopo da requisição, usando `CultureInfo.CurrentUICulture`. Evite capturá-la em um singleton.
- Para aplicar alterações no JSON, reinicie o processo. A biblioteca procura o nome exato da cultura resolvida, sem diferenciar maiúsculas e minúsculas no nome do arquivo.
- O atributo opcional `[FormatArguments(n)]` confere a sintaxe e a quantidade mínima de argumentos exigida pelo maior índice do formato. Ele permite repetir e reordenar argumentos. A formatação é feita pelo código consumidor.
- O projeto usa reflexão e foi desenvolvido para o runtime convencional do ASP.NET Core. Native AOT e trimming não foram validados.
- O fluxo em `.github/workflows/ci.yml` compila, executa os testes e gera o pacote em `artifacts/`. Em pushes na `main`, o job `publish` baixa o pacote desse build, faz login por OIDC e envia `artifacts/*.nupkg` ao NuGet.org. Pull requests e execuções manuais apenas geram o artefato.
- No GitHub, configure o secret `NUGET_USER` com o nome de usuário do NuGet. Em [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing), informe o proprietário da conta, o repositório `JsonGlot` e o arquivo `ci.yml`. Deixe o ambiente em branco. O fluxo usa uma chave temporária. Como `--skip-duplicate` ignora versões já publicadas, incremente a versão no projeto antes de lançar uma atualização.
- A versão do pacote está no projeto da biblioteca. As dependências de teste são gerenciadas pelo `Directory.Packages.props`. A solução usa xUnit v3 com Microsoft.Testing.Platform e admite também `dotnet test -c Release`.
