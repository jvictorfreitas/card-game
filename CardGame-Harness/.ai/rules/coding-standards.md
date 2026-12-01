# Padrões C# — CardGame
- Identificadores em inglês; textos de interface em português. Respeite convenções e target framework existentes.
- Prefira tipos explícitos para IDs, coordenadas, fases e resultados quando já adotados; evite abstrações especulativas, DSL, ECS, mensageria e frameworks extras.
- Encapsule coleções mutáveis e transições; não exponha setters que permitam violar invariantes. Definições devem ser profundamente imutáveis.
- Reutilize serviços e validadores existentes. Centralize compatibilidade, ações, transferência de zonas e cálculo de Poder; não duplique regras na UI.
- Falhas esperadas de gameplay usam o padrão de resultado existente; exceções para erros de programação conforme convenção do projeto.
- Eventos representam mudanças reais; não publique sucesso antes da confirmação da mutação. Use ordem estável quando a regra aprovada exigir determinismo.
- Testes xUnit com Arrange/Act/Assert, nomes descritivos, fixtures pequenas e RNG controlado. Não dependa de ordem de execução.
