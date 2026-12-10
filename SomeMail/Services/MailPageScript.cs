using System.Text.Json;
using SomeMail.Models;

namespace SomeMail.Services;

// Scripts que se ejecutan dentro de la página del correo: leer el correo abierto y rellenar el borrador.
public static class MailPageScript
{
    public const string MailStateKind = "somemail-mail-open";
    public const string ThreadKind = "somemail-thread";

    // Lo que se manda a la IA como mucho, para no pasarse con hilos muy largos
    private const int MaxMailChars = 30000;

    public static bool IsTrustedSource(MailProvider provider, string? source) =>
        source?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true
        && MailProviders.IsMailboxPage(provider, source);

    // Lee el correo abierto (para "Explicar correo") y avisa a la app cuando se abre o se cierra uno.
    // Los botones están en la app, fuera de la página, para no tapar nada de Gmail u Outlook.
    public static string Build(MailProvider provider) => """
        (() => {
          if (window.top !== window || location.hostname !== __HOST__) return;
          const STATE_KIND = __STATE_KIND__;
          const THREAD_KIND = __THREAD_KIND__;
          const GMAIL = __GMAIL__;
          const MAX = __MAX__;
          const visible = el => !!(el && el.offsetParent !== null);
          const clean = t => (t || '').replace(/\n{3,}/g, '\n\n').trim();

          // Gmail: asunto en h2.hP y cada mensaje desplegado del hilo en .a3s (los plegados no traen el cuerpo)
          function readGmail() {
            const subject = [...document.querySelectorAll('h2.hP')].find(visible);
            const bodies = [...document.querySelectorAll('div.a3s')].filter(visible);
            if (!subject || bodies.length === 0) return null;
            const parts = bodies.map(body => {
              const message = body.closest('div.adn, div[data-message-id]');
              const sender = message && message.querySelector('.gD');
              const date = message && message.querySelector('.g3');
              const from = sender ? (sender.getAttribute('name') || sender.innerText) + (sender.getAttribute('email') ? ' <' + sender.getAttribute('email') + '>' : '') : '';
              const head = [from && 'From: ' + from, date && 'Date: ' + (date.getAttribute('title') || date.innerText)].filter(Boolean).join('\n');
              return (head ? head + '\n\n' : '') + clean(body.innerText);
            });
            return { subject: clean(subject.innerText), text: parts.join('\n\n-----\n\n') };
          }

          // Outlook: el cuerpo de cada mensaje abierto lleva aria-label "Message body"/"Cuerpo del mensaje"
          function readOutlook() {
            const bodies = [...document.querySelectorAll('div[aria-label="Message body"], div[aria-label="Cuerpo del mensaje"], div[aria-label="Cuerpo de mensaje"]')].filter(visible);
            if (bodies.length === 0) return null;
            const pane = bodies[0].closest('div[role="main"]') || document;
            const heading = [...pane.querySelectorAll('[role="heading"]')].find(h => visible(h) && clean(h.innerText).length > 0);
            const text = bodies.map(b => clean(b.innerText)).join('\n\n-----\n\n');
            return { subject: heading ? clean(heading.innerText) : '', text };
          }

          function readOpenMail() {
            try {
              const mail = GMAIL ? readGmail() : readOutlook();
              if (!mail || mail.text.length === 0) return null;
              if (mail.text.length > MAX) mail.text = mail.text.slice(0, MAX);
              return mail;
            } catch (err) {
              return null;
            }
          }

          window.__somemailReadMail = readOpenMail;

          // Gmail no carga el texto de los mensajes plegados, pero su vista "Imprimir todo" trae el hilo entero.
          // Se pide como texto y se limpia a mano: Gmail no deja convertir HTML con DOMParser (Trusted Types)
          function htmlToText(html) {
            const text = html
              .replace(/<(script|style|head)[\s\S]*?<\/\1>/gi, '')
              .replace(/<br\s*\/?>/gi, '\n')
              .replace(/<hr[^>]*>/gi, '\n-----\n')
              .replace(/<\/(p|div|tr|li|h\d|table|blockquote)>/gi, '\n')
              .replace(/<\/t[dh]>/gi, ' ')
              .replace(/<[^>]+>/g, '')
              .replace(/&nbsp;/g, ' ').replace(/&lt;/g, '<').replace(/&gt;/g, '>')
              .replace(/&quot;/g, '"').replace(/&#39;/g, "'")
              .replace(/&#(\d+);/g, (_, n) => String.fromCodePoint(+n))
              .replace(/&#x([0-9a-f]+);/gi, (_, n) => String.fromCodePoint(parseInt(n, 16)))
              .replace(/&amp;/g, '&');
            return text.split('\n').map(l => l.replace(/[ \t]+/g, ' ').trim()).join('\n').replace(/\n{3,}/g, '\n\n').trim();
          }

          async function readGmailThread() {
            const heading = [...document.querySelectorAll('h2.hP')].find(visible);
            const ik = window.GLOBALS && window.GLOBALS[9];
            if (!heading || !ik) return null;
            const perm = heading.getAttribute('data-thread-perm-id');
            const legacy = heading.getAttribute('data-legacy-thread-id');
            if (!perm && !legacy) return null;
            const user = (location.pathname.match(/\/mail\/u\/(\d+)/) || [])[1] || '0';
            const url = '/mail/u/' + user + '/?ik=' + encodeURIComponent(ik) + '&view=pt&search=all&' +
              (perm ? 'permthid=' + encodeURIComponent(perm) : 'th=' + encodeURIComponent(legacy));
            const response = await fetch(url, { credentials: 'same-origin' });
            if (!response.ok) return null;
            let text = htmlToText(await response.text());
            if (text.length < 40) return null;
            // Si el hilo es muy largo se quedan los mensajes más recientes, que van al final
            if (text.length > MAX) text = text.slice(text.length - MAX);
            return { subject: clean(heading.innerText), text };
          }

          // Responde por postMessage porque ExecuteScriptAsync no espera a las promesas.
          // Si no se puede leer el hilo entero, manda lo que se ve en la página
          window.__somemailReadThread = id => {
            const send = mail => {
              try { window.chrome.webview.postMessage(JSON.stringify({ kind: THREAD_KIND, id, mail })); } catch (err) { }
            };
            (GMAIL ? readGmailThread() : Promise.resolve(null))
              .catch(() => null)
              .then(mail => send(mail || readOpenMail()));
          };

          // Al abrir o cerrar un correo o un borrador la página no recarga: se mira cada segundo
          let lastState = '';
          setInterval(() => {
            const open = readOpenMail() !== null;
            const compose = [...document.querySelectorAll('div[contenteditable="true"][role="textbox"]')].some(visible);
            const state = open + '|' + compose;
            if (state === lastState) return;
            lastState = state;
            try { window.chrome.webview.postMessage(JSON.stringify({ kind: STATE_KIND, open, compose })); } catch (err) { }
          }, 1000);
        })();
        """
        .Replace("__HOST__", JsonSerializer.Serialize(MailProviders.GetStartUri(provider).Host))
        .Replace("__STATE_KIND__", JsonSerializer.Serialize(MailStateKind))
        .Replace("__THREAD_KIND__", JsonSerializer.Serialize(ThreadKind))
        .Replace("__GMAIL__", provider == MailProvider.Gmail ? "true" : "false")
        .Replace("__MAX__", MaxMailChars.ToString(System.Globalization.CultureInfo.InvariantCulture));

    // Devuelve el correo abierto en JSON ({subject, text}) o null
    public const string ReadMailScript = "window.__somemailReadMail ? JSON.stringify(window.__somemailReadMail()) : 'null'";

    // Pide el hilo entero; la respuesta llega como mensaje ThreadKind con el mismo id
    public static string BuildReadThread(string requestId) =>
        "window.__somemailReadThread ? (window.__somemailReadThread(" + JsonSerializer.Serialize(requestId) + "), 'started') : 'missing'";

    // Rellena el borrador abierto (nuevo o respuesta). Devuelve "ok", "nosubject" (respuestas: no hay asunto),
    // "opening" (no había borrador y ha pulsado "Redactar"/"Nuevo correo", o "Responder" si openReply) o "nocompose".
    // El texto se mete con insertText para que Gmail y Outlook lo registren como si lo hubieras escrito.
    public static string BuildInsert(MailProvider provider, string subject, string body, bool allowOpen, bool openReply) => """
        (() => {
          const SUBJECT = __SUBJECT__;
          const BODY = __BODY__;
          const GMAIL = __GMAIL__;
          const ALLOW_OPEN = __ALLOW_OPEN__;
          const OPEN_REPLY = __OPEN_REPLY__;
          const visible = el => !!(el && el.offsetParent !== null);

          const bodies = [...document.querySelectorAll('div[contenteditable="true"][role="textbox"]')].filter(visible);
          const editor = bodies[bodies.length - 1];
          if (!editor) {
            if (!ALLOW_OPEN) return 'nocompose';
            // Para contestar se pulsa el último "Responder" visible (el del mensaje más reciente del hilo)
            const replies = OPEN_REPLY
              ? [...document.querySelectorAll('[role="button"], button, span.ams')].filter(visible).filter(b =>
                  /^(reply|responder)$/i.test((b.getAttribute('aria-label') || b.getAttribute('data-tooltip') || b.innerText || '').trim()))
              : [];
            const button = OPEN_REPLY
              ? replies[replies.length - 1]
              : GMAIL
              ? document.querySelector('div[gh="cm"]')
              : [...document.querySelectorAll('button')].find(b =>
                  /^(new mail|new message|nuevo correo|correo nuevo|nuevo mensaje)$/i.test((b.getAttribute('aria-label') || b.innerText || '').trim()));
            if (!button) return 'nocompose';
            button.click();
            return 'opening';
          }

          let subjectSet = false;
          if (SUBJECT) {
            const scope = editor.closest('div[role="dialog"], form, div[role="region"], div[role="main"]') || document;
            const input = [...scope.querySelectorAll('input')].filter(visible).find(i =>
              i.name === 'subjectbox' ||
              /asunto|subject/i.test((i.getAttribute('aria-label') || '') + ' ' + (i.getAttribute('placeholder') || '')));
            if (input) {
              const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
              setter.call(input, SUBJECT);
              input.dispatchEvent(new Event('input', { bubbles: true }));
              input.dispatchEvent(new Event('change', { bubbles: true }));
              subjectSet = true;
            }
          }

          // Al principio del cuerpo, encima de la firma o del texto citado
          editor.focus();
          const range = document.createRange();
          range.setStart(editor, 0);
          range.collapse(true);
          const selection = window.getSelection();
          selection.removeAllRanges();
          selection.addRange(range);
          document.execCommand('insertText', false, BODY + '\n\n');
          return subjectSet || !SUBJECT ? 'ok' : 'nosubject';
        })();
        """
        .Replace("__SUBJECT__", JsonSerializer.Serialize(subject))
        .Replace("__BODY__", JsonSerializer.Serialize(body))
        .Replace("__GMAIL__", provider == MailProvider.Gmail ? "true" : "false")
        .Replace("__ALLOW_OPEN__", allowOpen ? "true" : "false")
        .Replace("__OPEN_REPLY__", openReply ? "true" : "false");

    // Añade la firma al final del texto del borrador abierto, encima del correo citado si lo hay.
    // Devuelve "ok" o "nocompose".
    public static string BuildInsertSignature(string signature) => """
        (() => {
          const SIGNATURE = __SIGNATURE__;
          const visible = el => !!(el && el.offsetParent !== null);
          const bodies = [...document.querySelectorAll('div[contenteditable="true"][role="textbox"]')].filter(visible);
          const editor = (document.activeElement && bodies.find(b => b.contains(document.activeElement))) || bodies[bodies.length - 1];
          if (!editor) return 'nocompose';

          editor.focus();
          const range = document.createRange();
          const quote = editor.querySelector('.gmail_quote, .gmail_quote_container, #appendonsend, #divRplyFwdMsg, blockquote');
          let node = quote;
          while (node && node.parentNode !== editor) node = node.parentNode;
          if (node) range.setStartBefore(node);
          else range.selectNodeContents(editor);
          range.collapse(!!node);
          const selection = window.getSelection();
          selection.removeAllRanges();
          selection.addRange(range);
          document.execCommand('insertText', false, '\n\n' + SIGNATURE + (node ? '\n\n' : ''));
          return 'ok';
        })();
        """
        .Replace("__SIGNATURE__", JsonSerializer.Serialize(signature));
}
