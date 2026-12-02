# Preflight Check — 08C Playtests
**Data:** 2026-12-02
**Ambiente:** Windows 11, NVIDIA RTX 3060 12 GB VRAM, 32 GB RAM
**Executado por:** agente (Claude Code)

---

## Sumário executivo

| Categoria | Status |
|---|---|
| .NET SDK / Runtime | ⚠ AVISO (SDK 11 ativo sem global.json) |
| Godot Editor | ✅ COMPATIBLE |
| Godot.NET.Sdk / GodotSharp | ✅ COMPATIBLE |
| Build da solução | ✅ COMPATIBLE |
| Testes de regressão | ✅ COMPATIBLE |
| Catálogo (cards.json / decks.json) | ✅ COMPATIBLE |
| Cena principal | ✅ COMPATIBLE |
| Renderer | ✅ COMPATIBLE |
| Resolução / redimensionamento | ✅ COMPATIBLE |
| Export Templates (Windows) | ❌ MISSING |
| Validação headless | ✅ COMPATIBLE |
| UI 07D–07F (FusionPreview, HotSeat, PendingChoice, GameEnd) | ⚠ NÃO IMPLEMENTADA |

**Resultado:** o ambiente é compatível para executar o jogo no Godot Editor. Não há bloqueio técnico de ambiente. O bloqueio funcional são as etapas 07D–07F ainda não implementadas (ver seção de UI).

---

## Verificações detalhadas

### C01 — .NET SDK instalado

| Campo | Valor |
|---|---|
| Componente | .NET SDK |
| Versão esperada | 9.0.x |
| Versões encontradas | **9.0.203** e **11.0.100** |
| SDK ativo (sem global.json) | **11.0.100** |
| Status | ⚠ AVISO |

**Evidência:**
```
dotnet --list-sdks
9.0.203  [C:\Program Files\dotnet\sdk]
11.0.100 [C:\Program Files\dotnet\sdk]

dotnet --version
11.0.100
```

**Análise:** sem `global.json`, o .NET CLI seleciona automaticamente o SDK mais recente instalado (11.0.100). O `Godot.NET.Sdk/4.7.2` foi desenvolvido e validado para SDK 9.x. SDK 11 é retrocompatível para compilar `net9.0`, e o build atualmente passa com 0 erros e 0 warnings. O risco é baixo em prática, mas pode gerar comportamentos inesperados em builds futuros.

**Ação corretiva (recomendada, não urgente):** criar `global.json` na raiz do repositório para fixar o SDK em 9.0.203:
```json
{
  "sdk": {
    "version": "9.0.203",
    "rollForward": "latestFeature"
  }
}
```
Aguardar autorização antes de criar o arquivo.

---

### C02 — .NET Runtime

| Campo | Valor |
|---|---|
| Componente | .NET Runtime |
| Versão esperada | 9.0.x (net9.0) |
| Versões instaladas | 6.0.x, 7.0.x, 8.0.x, **9.0.4**, 11.0.0 |
| Status | ✅ COMPATIBLE |

**Evidência:**
```
Microsoft.NETCore.App 9.0.4 [C:\Program Files\dotnet\shared\Microsoft.NETCore.App]
```
Runtime net9.0 presente. Projetos compilam e executam contra `.NETCoreApp,Version=v9.0` conforme confirmado em `CardGame.Core.deps.json` e `CardGame.Godot.deps.json`.

---

### C03 — global.json

| Campo | Valor |
|---|---|
| Componente | global.json |
| Status | ❌ MISSING |

**Evidência:** nenhum arquivo `global.json` encontrado na raiz `D:\Repositories\card-game\`.

**Impacto:** SDK 11.0.100 é selecionado automaticamente em vez de 9.0.203. Ver C01 para ação corretiva.

---

### C04 — TargetFramework dos projetos

| Projeto | TargetFramework | Status |
|---|---|---|
| CardGame.Core | net9.0 | ✅ COMPATIBLE |
| CardGame.Godot | net9.0 | ✅ COMPATIBLE |
| CardGame.Core.Tests | net9.0 | ✅ COMPATIBLE |
| CardGame.CatalogGenerator | net9.0 | ✅ COMPATIBLE |
| CardGame.Simulator | net9.0 | ✅ COMPATIBLE |

**Evidência:** leitura direta dos arquivos `.csproj` de cada projeto.

---

### C05 — Godot Editor

| Campo | Valor |
|---|---|
| Componente | Godot Editor (Mono) |
| Versão esperada | 4.7.2 |
| Versão encontrada | **4.7.2.stable.mono** |
| Caminho | `C:\Users\jvict\Downloads\Godot_v4.7.2-stable_mono_win64 (1)\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe` |
| Status | ✅ COMPATIBLE |

**Evidência:**
```
Godot Engine v4.7.2.stable.mono.official.ed1daf0bf
(saída do headless --quit)
```
Arquivo executável confirmado em `Downloads\Godot_v4.7.2-stable_mono_win64 (1)\Godot_v4.7.2-stable_mono_win64\`.
NuGet packages bundled: `GodotSharp\Tools\nupkgs\Godot.NET.Sdk.4.7.2.nupkg`, `GodotSharp.4.7.2.nupkg`.

---

### C06 — Godot.NET.Sdk / GodotSharp

| Campo | Valor |
|---|---|
| Componente | Godot.NET.Sdk |
| Versão esperada | 4.7.2 |
| Versão em CardGame.Godot.csproj | `Sdk="Godot.NET.Sdk/4.7.2"` |
| Versão resolvida (NuGet) | 4.7.2 |
| GodotSharp resolvido | 4.7.2 |
| GodotSharpEditor resolvido | 4.7.2 |
| Godot.SourceGenerators resolvido | 4.7.2 |
| Status | ✅ COMPATIBLE |

**Evidência:**
```
dotnet list CardGame.Godot.csproj package
> GodotSharp               [4.7.2, )    4.7.2
> GodotSharpEditor         [4.7.2, )    4.7.2
> Godot.SourceGenerators   [4.7.2, )    4.7.2
```

---

### C07 — Compatibilidade Godot.NET.Sdk × .NET SDK

| Campo | Valor |
|---|---|
| Componente | Compatibilidade Godot.NET.Sdk/4.7.2 ↔ SDK 11.0.100 |
| Status | ⚠ AVISO (funcional, mas não testado pelo fabricante) |

**Evidência:** `GodotPlugins.runtimeconfig.json` especifica `"tfm": "net8.0"` com `rollForward: LatestMajor`. Isso permite que o runner do Godot use qualquer runtime major ≥ 8, inclusive net9.0 e net11. O build completo (`dotnet build CardGame.slnx`) passou com 0 erros e 0 warnings usando SDK 11.0.100. A validação headless encerrou com exit code 0.

**Ação corretiva:** ver C01 (adicionar global.json). Não urgente.

---

### C08 — Dependências NuGet (testes)

| Pacote | Versão solicitada | Versão resolvida | Status |
|---|---|---|---|
| Microsoft.NET.Test.Sdk | 17.12.0 | 17.12.0 | ✅ COMPATIBLE |
| xunit | 2.9.3 | 2.9.3 | ✅ COMPATIBLE |
| xunit.runner.visualstudio | 2.8.2 | 2.8.2 | ✅ COMPATIBLE |
| coverlet.collector | 6.0.4 | 6.0.4 | ✅ COMPATIBLE |

---

### C09 — Build da solução

| Campo | Valor |
|---|---|
| Componente | `dotnet build CardGame.slnx` |
| Status | ✅ COMPATIBLE |

**Evidência:**
```
Compilação com êxito.
    0 Aviso(s)
    0 Erro(s)
Tempo Decorrido 00:00:03.48
```
Projetos compilados: CardGame.Core, CardGame.Godot, CardGame.Simulator, CardGame.Core.Tests, CardGame.CatalogGenerator.

---

### C10 — Testes de regressão

| Campo | Valor |
|---|---|
| Componente | `dotnet test CardGame.Core.Tests` |
| Baseline esperado | 314 testes |
| Status | ✅ COMPATIBLE |

**Evidência:**
```
Aprovado!  – Com falha: 0, Aprovado: 314, Ignorado: 0, Total: 314, Duração: 85 ms
```

---

### C11 — project.godot

**Caminho:** `D:\Repositories\card-game\src\CardGame.Godot\project.godot`

| Parâmetro | Valor encontrado | Status |
|---|---|---|
| config_version | 5 (Godot 4) | ✅ COMPATIBLE |
| config/features | `["4.7", "C#"]` | ✅ COMPATIBLE |
| run/main_scene | `res://scenes/MainMenu.tscn` | ✅ COMPATIBLE |
| dotnet/project/assembly_name | `CardGame.Godot` | ✅ COMPATIBLE |
| window/size/viewport_width | 1920 | ✅ COMPATIBLE |
| window/size/viewport_height | 1080 | ✅ COMPATIBLE |
| window/stretch/mode | `canvas_items` | ✅ COMPATIBLE |
| rendering/renderer | `gl_compatibility` | ✅ COMPATIBLE |
| autoload/GameManager | `*res://autoload/GameManager.cs` | ✅ COMPATIBLE |

---

### C12 — Renderer

| Campo | Valor |
|---|---|
| Componente | Renderer Godot |
| Configurado | `gl_compatibility` (OpenGL) |
| Hardware disponível | NVIDIA RTX 3060 12 GB |
| Status | ✅ COMPATIBLE |

`gl_compatibility` é compatível com qualquer GPU moderna; a RTX 3060 suporta OpenGL 4.6+. Vulkan (`forward_plus`) seria preferível para performance, mas não é requisito do MVP.

---

### C13 — Cena principal

| Campo | Valor |
|---|---|
| Componente | `res://scenes/MainMenu.tscn` |
| Arquivo | `src/CardGame.Godot/scenes/MainMenu.tscn` |
| Status | ✅ COMPATIBLE |

**Evidência:** arquivo presente, abre `GameScene.tscn` ao pressionar "Jogar". Validado pela execução headless sem erro de recurso faltante.

---

### C14 — Resolução e redimensionamento

| Campo | Valor |
|---|---|
| Componente | Configuração de resolução (DEC-UI-002) |
| Referência | 1920 × 1080 |
| Redimensionamento | `canvas_items` (escalonamento proporcional) |
| Status para 1920×1080 | ✅ COMPATIBLE (configuração correta) |
| Status para 1280×720 | ⚠ NOT VERIFIED (requer validação visual no Editor) |

**Nota:** a verificação visual em 1280×720 não pode ser realizada por testes headless — requer execução com janela redimensionada no Godot Editor.

---

### C15 — Catálogo embarcado (cards.json / decks.json)

| Campo | Valor |
|---|---|
| Componente | `CardGame.Core.data.cards.json` (EmbeddedResource) |
| cards.json | 146.853 bytes, schemaVersion=1, catalogVersion=1.0.0, 432 cartas |
| decks.json | 5.609 bytes, schemaVersion=1, 2 decks (starter-order, starter-destruction) |
| Carregamento runtime | Confirmado pelo headless: `[GameManager] Catalog loaded: 432 cards.` |
| Status | ✅ COMPATIBLE |

**Evidência do headless:**
```
[GameManager] Catalog loaded: 432 cards.
EXIT:0
```

---

### C16 — Export Templates (Windows)

| Campo | Valor |
|---|---|
| Componente | Godot Export Templates 4.7.2 |
| Pasta | `C:\Users\jvict\AppData\Roaming\Godot\export_templates\` |
| Status | ❌ MISSING |

**Evidência:** pasta `export_templates` existe mas está vazia (0 arquivos).

**Impacto:** impossível gerar `.exe` Windows standalone. Não é bloqueio para executar o jogo no Godot Editor para os playtests 08C.

**Ação corretiva (se necessário):** no Godot Editor → Editor → Export → Download and Install → versão 4.7.2 (stable mono). Aguardar autorização.

---

### C17 — export_presets.cfg

| Campo | Valor |
|---|---|
| Componente | export_presets.cfg |
| Arquivo | `src/CardGame.Godot/export_presets.cfg` |
| Status | ❌ MISSING |

**Impacto:** sem configuração de exportação salva. Não é bloqueio para editor playtests.

---

### C18 — UI etapas 07D–07F

| Componente | Esperado | Status |
|---|---|---|
| FusionPreview (07D) | Cena + script implementados | ⚠ NÃO IMPLEMENTADO |
| HotSeatOverlay (07E) | Cena + script implementados | ⚠ NÃO IMPLEMENTADO |
| PendingChoicePanel (07F) | Cena + script implementados | ⚠ NÃO IMPLEMENTADO |
| GameEndPanel (07F) | Cena + script implementados | ⚠ NÃO IMPLEMENTADO |

**Evidência:** `grep -r "FusionPreview\|HotSeatOverlay\|PendingChoicePanel\|GameEndPanel"` encontrou apenas referências em comentários:
- `GameManager.cs:74` — comentário doc para `FusionPreview`
- `GameScene.cs:247–249` — `// GameEndPanel handled in 07F`
- `GameScene.cs:44` — `_bottomPlayer; // updated on TurnStartedEvent (HotSeat)`

**Impacto nos playtests:**

| Fluxo | Impacto |
|---|---|
| Fusão (prévia obrigatória, DEC-UI-006) | ❌ FusionPreview ausente — jogador não vê carta resultante antes de confirmar. Bloqueante para R03 |
| Hot Seat (troca de jogador, DEC-UI-005) | ❌ HotSeatOverlay ausente — mão do jogador anterior fica visível. Bloqueante para R03 |
| Escolhas pendentes de habilidades (DEC-UI-003) | ❌ PendingChoicePanel ausente — jogador não pode selecionar alvos pela UI |
| Encerramento de partida | ❌ GameEndPanel ausente — sem tela de resultado ao fim da partida |
| Seleção, invocação, movimento, ataque, encerramento de turno | ✅ Implementados em 07C (SelectionController, ActionPanel) |

**Conclusão:** os playtests 08C requerem 07D–07F completos para cobrir todos os fluxos obrigatórios de ACCEPTANCE_CRITERIA e RELEASE_CHECKLIST R03. Recomenda-se implementar 07D–07F antes de iniciar as sessões de playtest.

---

### C19 — Validação headless

| Campo | Valor |
|---|---|
| Componente | Godot headless (`--headless --quit`) |
| Comando executado | ver seção "Comandos" abaixo |
| Exit code | **0** |
| Saída | `[GameManager] Catalog loaded: 432 cards.` |
| Erros de inicialização | Nenhum |
| Status | ✅ COMPATIBLE |

**Nota:** a validação headless confirma que o autoload GameManager inicializa corretamente, o catálogo embedded é carregado, e o projeto não produz erros de script em startup. Não substitui validação visual (DEC-UI-002, DEC-UI-003, DEC-UI-004, DEC-UI-007).

---

## Comandos

### Caminho do project.godot
```
D:\Repositories\card-game\src\CardGame.Godot\project.godot
```

### Abrir no Godot Editor
```powershell
& "C:\Users\jvict\Downloads\Godot_v4.7.2-stable_mono_win64 (1)\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" "D:\Repositories\card-game\src\CardGame.Godot\project.godot"
```

### Executar o jogo diretamente (sem abrir o Editor)
```powershell
& "C:\Users\jvict\Downloads\Godot_v4.7.2-stable_mono_win64 (1)\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path "D:\Repositories\card-game\src\CardGame.Godot"
```

### Validação headless (CI / preflight)
```powershell
& "C:\Users\jvict\Downloads\Godot_v4.7.2-stable_mono_win64 (1)\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" --path "D:\Repositories\card-game\src\CardGame.Godot" --headless --quit
# Saída esperada: "[GameManager] Catalog loaded: 432 cards."  — Exit code 0
```

### Build e testes (PowerShell)
```powershell
cd D:\Repositories\card-game
dotnet build CardGame.slnx
dotnet test tests\CardGame.Core.Tests\CardGame.Core.Tests.csproj --no-build
```

---

## Dependências ausentes — instalação

### Export Templates (opcional, não bloqueia 08C)
1. Abrir Godot Editor.
2. Menu **Editor → Export**.
3. Clicar **Download and Install** → selecionar versão **4.7.2 (stable, mono)**.
4. Aguardar download (~250 MB).

### global.json (recomendado, aguardar autorização)
Criar `D:\Repositories\card-game\global.json`:
```json
{
  "sdk": {
    "version": "9.0.203",
    "rollForward": "latestFeature"
  }
}
```

---

## Itens bloqueantes para 08C (playtests humanos)

| ID | Item | Bloqueio |
|---|---|---|
| BLK-01 | 07D FusionPreview não implementado | Fusão sem prévia (R03, DEC-UI-006) |
| BLK-02 | 07E HotSeatOverlay não implementado | Privacidade de mão não protegida (R03, DEC-UI-005) |
| BLK-03 | 07F PendingChoicePanel não implementado | Escolhas obrigatórias de habilidade inoperáveis pela UI |
| BLK-04 | 07F GameEndPanel não implementado | Partida encerra sem tela de resultado |

**Recomendação:** implementar 07D–07F antes de iniciar as 25 sessões de playtest humano. O ambiente técnico (SDK, Godot, build, catálogo) está pronto. Aguardo decisão sobre o próximo passo.

---

*Relatório gerado automaticamente. Validação visual requer execução no Godot Editor pelo playtester.*
