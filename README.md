# 🚚 Projeto INOVA

Aplicativo Android de gestão logística e de frotas para empresas de transporte. Permite controlar caminhões, motoristas, rotas, viagens e o financeiro da empresa. Os dados são salvos primeiro no aparelho e sincronizados com a nuvem quando há internet, então o app continua funcionando em trechos sem sinal.

👥 **Grupo INOVA:** Maria Eduarda, Paulo Vinicius, Paulo Gabriel, Thiago Brito, Bruno Cogo, Thiago Marcelino e Régis Anael.

---

## 📑 Sumário

- [📖 Descrição](#-descrição)
- [🛠️ Tecnologias](#️-tecnologias)
- [📁 Estrutura do repositório](#-estrutura-do-repositório)
- [📸 Telas](#-telas)
- [💻 Compilar e executar](#-compilar-e-executar)
- [📲 Gerar o APK e instalar no celular](#-gerar-o-apk-e-instalar-no-celular)
- [🔑 Usuário de teste](#-usuário-de-teste)
- [🧯 Problemas comuns](#-problemas-comuns)

---

## 📖 Descrição

O app liga cada movimentação financeira a uma viagem, com sua rota, caminhão e motorista, para que a empresa saiba quanto cada viagem realmente rendeu.

**Principais recursos:**

- 💰 Lançamento de entradas e saídas, com categoria, valor, data, forma de pagamento e viagem associada
- ⛽ Gastos na estrada com foto de comprovante (câmera ou galeria)
- 📊 Lançamentos pagos e pendentes, com saldo atual e projeção de caixa
- 🏦 Cadastro de dívidas e financiamentos, com geração automática das parcelas
- 🚛 Cadastro de veículos, motoristas, rotas e viagens
- 🔧 Plano de manutenção por quilometragem
- 🧾 Extrato por viagem
- 📄 Exportação de relatórios em PDF e CSV
- 🔐 Login por e-mail e senha ou conta Google
- 👤 Perfis de acesso: Administrador, Gestor de Rotas, Financeiro e Motorista

---

## 🛠️ Tecnologias

- 🟣 .NET MAUI (C# e XAML) com .NET 10
- 🧩 MVVM com CommunityToolkit.Mvvm e injeção de dependência
- 🗄️ SQLite (sqlite-net-pcl) para o banco local
- ☁️ Supabase (PostgreSQL, Auth e Storage) como backend
- 📈 LiveCharts para os gráficos
- 🔑 Autenticação com JWT e login Google via WebAuthenticator

---

## 📁 Estrutura do repositório

```
Projeto-INOVA/
├── InovaLog.slnx
├── InovaLog/
│   ├── Models/
│   ├── ViewModels/
│   ├── Views/
│   ├── Services/
│   ├── Platforms/
│   ├── Resources/
│   ├── MauiProgram.cs
│   ├── Secrets.cs
│   └── InovaLog.csproj
├── docs/
└── README.md
```

O código do aplicativo está todo em `InovaLog/`. As telas ficam em `Views`, a lógica de cada tela em `ViewModels` e as entidades em `Models`. O acesso ao banco local, à autenticação e à sincronização fica em `Services`. A pasta `docs` guarda a documentação e as imagens usadas neste README.

---

## 📸 Telas

| Login | Início | Financeiro |
|:---:|:---:|:---:|
| <img src="docs/imagens/login.png" width="220" alt="Login"> | <img src="docs/imagens/inicio.png" width="220" alt="Início"> | <img src="docs/imagens/financeiro.png" width="220" alt="Financeiro"> |

| Nova despesa | Frota | Cadastro de usuários |
|:---:|:---:|:---:|
| <img src="docs/imagens/nova-despesa.png" width="220" alt="Nova despesa"> | <img src="docs/imagens/frota.png" width="220" alt="Frota"> | <img src="docs/imagens/cadastro-usuarios.png" width="220" alt="Cadastro de usuários"> |

---

## 💻 Compilar e executar

### ✅ Requisitos

- Git
- .NET SDK 10
- Visual Studio com a carga de trabalho "Desenvolvimento para dispositivos móveis com .NET" (ou Visual Studio Code com a extensão .NET MAUI)
- Android SDK e um emulador Android, ou um celular Android com depuração USB

Confira as versões instaladas:

```
git --version
dotnet --version
```

Instale a carga de trabalho do MAUI:

```
dotnet workload install maui
```

### 📥 Clonar

Primeiro escolha a pasta onde o projeto vai ficar e abra o terminal nela. Depois clone o repositório:

```
cd C:\Projetos
git clone https://github.com/xpaulogabriel/Projeto-INOVA.git
cd Projeto-INOVA
```

💡 No Windows também dá para abrir a pasta no Explorador de Arquivos, clicar com o botão direito e escolher "Abrir no Terminal" antes de rodar o `git clone`.

### 📦 Restaurar os pacotes

```
dotnet restore InovaLog/InovaLog.csproj
```

### 🔨 Compilar

```
dotnet build InovaLog/InovaLog.csproj -f net10.0-android
```

### ▶️ Executar

No Visual Studio, abra o arquivo `InovaLog.slnx`, escolha Android como plataforma, selecione o emulador ou o celular conectado e pressione F5.

Pela linha de comando:

```
dotnet build InovaLog/InovaLog.csproj -f net10.0-android -t:Run
```

⏳ A primeira execução demora mais, porque o emulador precisa iniciar e o app ser instalado.

---

## 📲 Gerar o APK e instalar no celular

### 1️⃣ Gerar o APK

Na raiz do repositório:

```
dotnet publish InovaLog/InovaLog.csproj -f net10.0-android -c Release -p:AndroidPackageFormat=apk
```

O arquivo é criado em:

```
InovaLog/bin/Release/net10.0-android/publish/
```

Use o arquivo que termina em `-Signed.apk`, por exemplo `com.companyname.inovalog-Signed.apk`.

Pelo Visual Studio também é possível: clique com o botão direito no projeto InovaLog, escolha Publicar, depois Ad Hoc, crie ou selecione uma chave de assinatura e salve como APK.

### 2️⃣ Preparar o celular

1. Abra Configurações > Sobre o telefone.
2. Toque 7 vezes em Número da versão para liberar as Opções do desenvolvedor.
3. Em Configurações > Sistema > Opções do desenvolvedor, ative a Depuração USB. Isso só é necessário para instalar por cabo.

### 3️⃣ Instalar

**Opção A: direto no celular**

1. Envie o APK para o celular (cabo, Google Drive, WhatsApp, e-mail ou Bluetooth).
2. Abra o arquivo pelo app Arquivos.
3. Se o Android pedir, permita a instalação de apps desta fonte.
4. Toque em Instalar e depois em Abrir.

**Opção B: por cabo com ADB**

1. Conecte o celular ao computador e aceite a mensagem de depuração USB.
2. Confira se o aparelho aparece na lista:

```
adb devices
```

3. Instale o APK:

```
adb install -r caminho/para/com.companyname.inovalog-Signed.apk
```

**Opção C: pelo Visual Studio**

Com o celular conectado e a depuração USB ativa, selecione o aparelho na lista de dispositivos e pressione Ctrl + F5.

---

## 🔑 Usuário de teste

- 📧 **E-mail:** testepedropalmuti@gmail.com
- 🔒 **Senha:** pG05082004

---

## 🧯 Problemas comuns

| Problema | O que fazer |
|---|---|
| `workload maui not found` | Rode `dotnet workload install maui` e reabra o terminal. |
| Erro dizendo que o SDK não suporta `net10.0` | Instale o .NET SDK 10 e confira com `dotnet --version`. |
| Android SDK não encontrado | No Visual Studio, abra Ferramentas > Android > Gerenciador de SDK e instale a plataforma pedida. |
| Emulador não inicia ou está lento | Ative a virtualização na BIOS e o Hyper-V / Windows Hypervisor Platform. |
| `adb devices` não mostra o celular | Troque o cabo ou a porta USB, use o modo Transferência de arquivos e aceite a depuração. |
| "App não instalado" | Desinstale a versão anterior, que pode ter sido assinada com outra chave, e instale de novo. |
| Login Google não volta para o app | Confira se `inovalog://login-callback` está nas URLs de redirecionamento do Supabase. |
