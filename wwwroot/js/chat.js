// Asistente de Querencia (módulo de IA): chat flotante que consulta a
// /Asistente/Chat. El historial vive solo en esta pestaña.
"use strict";

(() => {
    const abrir = document.getElementById("chatAbrir");
    const panel = document.getElementById("chatPanel");
    if (!abrir || !panel) return;

    const cerrar = document.getElementById("chatCerrar");
    const lista = document.getElementById("chatMensajes");
    const form = document.getElementById("chatForm");
    const texto = document.getElementById("chatTexto");
    const sugerencias = document.getElementById("chatSugerencias");
    const historial = [];
    let ocupado = false;

    function alternar(mostrar) {
        panel.hidden = !mostrar;
        abrir.setAttribute("aria-expanded", mostrar ? "true" : "false");
        if (mostrar) texto.focus();
    }

    abrir.addEventListener("click", () => alternar(panel.hidden));
    cerrar.addEventListener("click", () => { alternar(false); abrir.focus(); });
    document.addEventListener("keydown", (e) => { if (e.key === "Escape" && !panel.hidden) { alternar(false); abrir.focus(); } });

    // Texto seguro: se escapa todo y solo se habilitan **negrita** y enlaces
    // internos en formato [texto](/ruta).
    function formatear(t) {
        const esc = t.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
        return esc
            .replace(/\*\*(.+?)\*\*/g, "<strong>$1</strong>")
            .replace(/\[([^\]]+)\]\((\/[A-Za-z0-9\/_\-?=&;]*)\)/g, '<a href="$2">$1</a>');
    }

    function agregar(rol, contenido, clase) {
        const div = document.createElement("div");
        div.className = `burbuja ${clase || rol}`;
        if (rol === "asistente" && !clase) div.innerHTML = formatear(contenido);
        else div.textContent = contenido;
        lista.appendChild(div);
        lista.scrollTop = lista.scrollHeight;
        return div;
    }

    async function enviar(pregunta) {
        pregunta = pregunta.trim();
        if (!pregunta || ocupado) return;
        ocupado = true;
        sugerencias.hidden = true;

        agregar("usuario", pregunta);
        texto.value = "";

        const espera = document.createElement("div");
        espera.className = "burbuja asistente escribiendo";
        espera.setAttribute("aria-label", "El asistente está escribiendo");
        espera.innerHTML = "<span></span><span></span><span></span>";
        lista.appendChild(espera);
        lista.scrollTop = lista.scrollHeight;

        try {
            const r = await Q.post("/Asistente/Chat", { mensaje: pregunta, historial: historial.slice(-10) });
            espera.remove();
            if (r.ok) {
                agregar("asistente", r.mensaje);
                historial.push({ rol: "usuario", texto: pregunta }, { rol: "asistente", texto: r.mensaje });
            } else {
                agregar("asistente", r.mensaje, "error");
            }
        } catch {
            espera.remove();
            agregar("asistente", "No pudimos conectarnos. Revisá tu conexión y probá de nuevo.", "error");
        } finally {
            ocupado = false;
            texto.focus();
        }
    }

    form.addEventListener("submit", (e) => { e.preventDefault(); enviar(texto.value); });
    sugerencias.addEventListener("click", (e) => {
        const b = e.target.closest("button");
        if (b) enviar(b.textContent);
    });
})();
