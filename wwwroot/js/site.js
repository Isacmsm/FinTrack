// Comportamentos compartilhados das telas. Sem framework de componentes: o
// visual é todo Tailwind, e o pouco de interação que precisa de JS mora aqui.
//
// Mostrar/esconder usa a classe 'hidden' do Tailwind. Os campos de erro são
// selecionados por '.erro-input', uma classe semântica — nunca por classe de
// cor, senão mudar a cor do erro faria o JS parar de achar os campos.

function mostrarErros(xhr) {
    // 400 é o status dos três destinos do Util.TratarErro. 429 vem do rate
    // limiter do login (Program.cs), que também responde com {mensagem}.
    if ((xhr.status === 400 || xhr.status === 429) && xhr.responseJSON) {
        const erros = xhr.responseJSON;

        if (erros.errosInput) {
            erros.errosInput.forEach(function (erro) {
                const span = $('#erro' + erro.nomeInput.charAt(0).toUpperCase() + erro.nomeInput.slice(1));
                span.text(erro.mensagem).removeClass('hidden');
            });
        }

        if (erros.mensagem) {
            $('#erroGeral').text(erros.mensagem).removeClass('hidden');
        }
    } else {
        $('#erroGeral').text('Erro ao conectar. Tente novamente.').removeClass('hidden');
    }
}

function limparErros() {
    $('.erro-input').addClass('hidden').text('');
    $('#erroGeral').addClass('hidden').text('');
}

// ---------------------------------------------------------------------------
// Modal: <dialog> nativo. criarModal('id') devolve {show, hide}. Fecha com
// Esc (nativo do <dialog>), com qualquer [data-fechar-modal] e com clique no
// fundo escuro.
// ---------------------------------------------------------------------------
function criarModal(id) {
    const dialogo = document.getElementById(id);
    return {
        show: function () { dialogo.showModal(); },
        hide: function () { dialogo.close(); }
    };
}

document.addEventListener('click', function (e) {
    const fechar = e.target.closest('[data-fechar-modal]');
    if (fechar) {
        fechar.closest('dialog').close();
        return;
    }
    // Clique no próprio <dialog>, fora do conteúdo, é clique no fundo.
    if (e.target.tagName === 'DIALOG') e.target.close();
});

// ---------------------------------------------------------------------------
// Expandir/recolher: <button data-expandir="#alvo" aria-expanded="false">.
// Alterna 'hidden' no alvo e mantém aria-expanded, que o CSS usa pra girar
// a seta (group-aria-expanded:rotate-180).
// ---------------------------------------------------------------------------
document.addEventListener('click', function (e) {
    const botao = e.target.closest('[data-expandir]');
    if (!botao) return;

    const alvo = document.querySelector(botao.dataset.expandir);
    const abrir = alvo.classList.contains('hidden');
    alvo.classList.toggle('hidden', !abrir);
    botao.setAttribute('aria-expanded', abrir ? 'true' : 'false');
});

// ---------------------------------------------------------------------------
// Menu suspenso: <button data-menu="#alvo" aria-expanded="false">. Fecha ao
// clicar fora ou no Esc.
// ---------------------------------------------------------------------------
function fecharMenus(exceto) {
    document.querySelectorAll('[data-menu][aria-expanded="true"]').forEach(function (botao) {
        if (botao === exceto) return;
        document.querySelector(botao.dataset.menu).classList.add('hidden');
        botao.setAttribute('aria-expanded', 'false');
    });
}

document.addEventListener('click', function (e) {
    const botao = e.target.closest('[data-menu]');
    if (botao) {
        const alvo = document.querySelector(botao.dataset.menu);
        const abrir = alvo.classList.contains('hidden');
        fecharMenus(botao);
        alvo.classList.toggle('hidden', !abrir);
        botao.setAttribute('aria-expanded', abrir ? 'true' : 'false');
        return;
    }
    fecharMenus();
});

document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape') fecharMenus();
});
