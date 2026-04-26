# GastroRepasse – Guia de Instalação e Uso

## O que o sistema faz

Cruza automaticamente:
- **Tabelas da clínica** (consultas e exames exportados do sistema do consultório)
- **Demonstrativos das operadoras** (UNIMED e outras) com os pagamentos do mês

Identifica automaticamente:
- Procedimentos **não pagos após 60 dias** → para iniciar recurso
- Registros com **glosa** → para recurso junto à operadora
- Arquivos **duplicados** → ignorados automaticamente

---

## Pré-requisitos

1. **Visual Studio 2022** (Community, Professional ou Enterprise)
   - Workload instalado: **ASP.NET and web development**
   - Baixe em: https://visualstudio.microsoft.com/

2. **.NET 8 SDK** (incluído no Visual Studio 2022 atualizado)
   - Verificar: abra o Prompt de Comando e digite `dotnet --version`
   - Deve aparecer algo como `8.0.xxx`

3. **NuGet** (já vem com o Visual Studio)

---

## Passo a Passo – Primeira Execução

### 1. Abrir o projeto no Visual Studio

1. Extraia o arquivo ZIP em uma pasta de sua preferência (ex: `C:\Projetos\GastroRepasse`)
2. Abra o Visual Studio
3. Clique em **"Open a project or solution"**
4. Navegue até a pasta e selecione o arquivo `GastroRepasse.csproj`

### 2. Restaurar pacotes NuGet

O Visual Studio fará isso automaticamente ao abrir. Se não fizer:
- Menu: **Tools → NuGet Package Manager → Package Manager Console**
- Digite: `dotnet restore`

### 3. Criar o banco de dados via Migration

> ⚠ **Este passo é obrigatório na primeira vez!**

No Visual Studio, abra o **Package Manager Console**:
- Menu: **Tools → NuGet Package Manager → Package Manager Console**

Digite o comando abaixo e pressione Enter:

```
Update-Database
```

Você verá uma mensagem como:
```
Applying migration '20260425000000_InitialCreate'.
Done.
```

O banco `gastrorepasse.db` será criado automaticamente na pasta do projeto.

> **Nota sobre Migrations futuras:** Quando houver atualização do sistema que modifique o banco, basta rodar `Update-Database` novamente — seus dados existentes serão preservados.

### 4. Executar o sistema

- Pressione **F5** (ou o botão ▶ verde "https" no topo)
- O navegador abrirá automaticamente em `https://localhost:7200`
- Aceite o certificado de desenvolvimento se solicitado

---

## Como usar o sistema

### Importando arquivos

Acesse o menu **"Importar Arquivos"** na barra lateral.

**Arquivos da clínica (Excel .xlsx):**
- Selecione o tipo: "Clínica – Consultas" ou "Clínica – Exames/Procedimentos"
- Ou deixe em "Detectar automaticamente"
- Arraste o arquivo ou clique na zona de upload

**Arquivos das operadoras (CSV):**
- Para UNIMED: use o arquivo "ANALITICO" exportado do portal
- Deixe o tipo em "Detectar automaticamente"
- Pode enviar múltiplos arquivos do mesmo mês juntos

**Regras de deduplicação:**
- O sistema detecta arquivos já importados pelo nome e conteúdo
- Pacientes com múltiplos procedimentos na mesma data são aceitos normalmente
- Mesmo paciente em datas diferentes = registros separados

### Dashboard

Mostra um resumo geral:
- Total de procedimentos vs pagamentos
- Honorários recebidos e glosas
- Alerta de não pagos acima de 60 dias
- Resumo por convênio

### Recursos / Glosas

Tela principal para gestão de cobranças:
- **Não pagos +60 dias:** procedimentos da clínica sem nenhum pagamento vinculado após 60 dias
- **Glosas:** registros da operadora com valor glosado (código de glosa preenchido)

### Vinculação automática

O sistema tenta vincular cada pagamento da operadora ao procedimento da clínica:
1. Primeiro tenta pelo **número da guia**
2. Se não encontrar, tenta por **nome do paciente + data**

Pagamentos sem vínculo aparecem como "Sem match" — pode indicar atendimento em outro local ou guia diferente.

---

## Adicionando novas Migrations (para desenvolvedores)

Se no futuro precisar alterar o banco de dados (adicionar campos, tabelas, etc.):

1. Altere os modelos em `Models/Models.cs`
2. No Package Manager Console:
   ```
   Add-Migration NomeDaAlteracao
   Update-Database
   ```

---

## Solução de Problemas Comuns

| Problema | Solução |
|----------|---------|
| `Update-Database` falha | Verifique se o projeto compila (F6 → Build) |
| Arquivo não importado | Verifique se não está duplicado; tente renomear |
| CSV não reconhecido | Confirme que é o analítico da UNIMED (começa com "IDENTIFICADOR PAGAMENTO:") |
| Demonstrativo rejeitado | A operadora informou no arquivo que ainda não está finalizado — aguarde e baixe novamente |
| Navegador não abre | Acesse manualmente: http://localhost:5200 |

---

## Estrutura do Projeto

```
GastroRepasse/
├── Controllers/     → Lógica das telas
├── Data/            → Conexão com o banco (Entity Framework)
├── Migrations/      → Histórico de versões do banco
├── Models/          → Estrutura dos dados
├── Services/        → Lógica de importação e processamento
├── Views/           → Telas HTML
│   ├── Home/        → Dashboard
│   ├── Importacao/  → Upload de arquivos
│   ├── Procedimentos/ → Lista e detalhes
│   ├── Pagamentos/  → Pagamentos das operadoras
│   └── Recursos/    → Glosas e não pagos
└── wwwroot/         → CSS e JavaScript
    gastrorepasse.db → Banco de dados SQLite (criado após Update-Database)
```
