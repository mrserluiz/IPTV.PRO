# Memória de contexto: IPTV.PRO / XCIPTV-PC

- ID: `IPTV_PRO`
- Escopo: somente este projeto.
- Índice: [Manual Memory System](https://github.com/mrserluiz/MANUAL-MEMORY-SYSTEM/blob/main/memories/INDEX.md).

## Updates

UPDATE > 02/12/26 - 23:02 - M001A

**Objetivo.** Cliente independente de mídia para Windows, com interface de TV ao vivo, filmes e séries e player integrado com VLC.

**Estado verificado no repositório.** O código é C# com WinForms. O README registra, a partir da navegação 0.2.3, categorias e favoritos separados, início de TV ao vivo com um clique e retorno do player à tela de origem. A tela cheia preserva a janela principal. O workflow Windows inclui testes com mídia local; isso não valida a reprodução em todo provedor, aparelho ou controle.

**Decisão de continuidade.** Manter previsível a transição entre lista, sinopse, player e tela cheia. Mudanças de navegação não devem criar outra janela nem perder a seleção de origem.

**Próxima validação.** Exercitar em Windows a navegação por teclado e controle remoto, em janela normal e tela cheia, incluindo a devolução de foco ao voltar do vídeo. Separar o que o workflow testa do que só um aparelho real confirma. Não registrar credenciais nem endereços privados de provedores.

**Fontes.** [README](../README.md), [interface de navegação](../NavigationUi.cs), [integração VLC](../EmbeddedVlc.cs) e [workflow Windows](../.github/workflows/windows.yml).

<END UPDATE>
