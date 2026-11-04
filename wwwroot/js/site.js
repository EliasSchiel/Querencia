// Querencia — utilidades comunes: AJAX con token antiforgery, avisos y
// confirmaciones con SweetAlert2, botones de acción declarativos y modales.
"use strict";

const Q = (() => {
    const colores = { confirmar: "#2E4A3B", cancelar: "#8A938C", peligro: "#C4675C" };

    function token() {
        const input = document.querySelector('#af-token input[name="__RequestVerificationToken"]');
        return input ? input.value : "";
    }

    async function post(url, datos) {
        const esForm = datos instanceof FormData;
        const opciones = {
            method: "POST",
            headers: { "RequestVerificationToken": token(), "X-Requested-With": "XMLHttpRequest" },
            body: esForm ? datos : JSON.stringify(datos ?? {})
        };
        if (!esForm) opciones.headers["Content-Type"] = "application/json";

        const r = await fetch(url, opciones);
        if (r.redirected && r.url.includes("/Cuenta/Login")) {
            return { ok: false, mensaje: "Para hacer esto tenés que ingresar con tu cuenta." };
        }
        const tipo = r.headers.get("content-type") || "";
        if (tipo.includes("application/json")) return await r.json();
        if (tipo.includes("text/html") && r.ok) return { html: await r.text() };
        if (r.status === 401) return { ok: false, mensaje: "Tu sesión terminó. Volvé a ingresar." };
        if (r.status === 403) return { ok: false, mensaje: "No tenés permiso para hacer esto." };
        return { ok: false, mensaje: "Algo salió mal. Probá de nuevo." };
    }

    function aviso(mensaje, tipo = "success") {
        return Swal.fire({
            toast: true,
            position: "top-end",
            icon: tipo,
            title: mensaje,
            showConfirmButton: false,
            timer: tipo === "error" ? 6000 : 3800,
            timerProgressBar: true
        });
    }

    function error(mensaje) {
        return Swal.fire({ icon: "error", title: "No se pudo completar", text: mensaje, confirmButtonColor: colores.confirmar, confirmButtonText: "Entendido" });
    }

    async function confirmar({ titulo, texto = "", boton = "Confirmar", peligro = false }) {
        const r = await Swal.fire({
            title: titulo,
            text: texto,
            icon: peligro ? "warning" : "question",
            showCancelButton: true,
            confirmButtonText: boton,
            cancelButtonText: "Volver",
            confirmButtonColor: peligro ? colores.peligro : colores.confirmar,
            cancelButtonColor: colores.cancelar,
            reverseButtons: true,
            focusCancel: peligro
        });
        return r.isConfirmed;
    }

    return { token, post, aviso, error, confirmar, colores };
})();

// --------------------------------------------------------------------------
// Botones con data-accion: confirman con SweetAlert, hacen POST por AJAX y
// recargan o quitan la fila. Ej.:
// <button data-accion="/Mascotas/Eliminar/3" data-confirmar="¿Eliminar a Lola?"
//         data-boton="Eliminar" data-peligro="true" data-quitar=".fila-item">
document.addEventListener("click", async (ev) => {
    const btn = ev.target.closest("[data-accion]");
    if (!btn) return;
    ev.preventDefault();

    const d = btn.dataset;
    if (d.confirmar) {
        const ok = await Q.confirmar({ titulo: d.confirmar, texto: d.texto || "", boton: d.boton || "Confirmar", peligro: d.peligro === "true" });
        if (!ok) return;
    }

    btn.disabled = true;
    try {
        const r = await Q.post(d.accion);
        if (!r.ok) { await Q.error(r.mensaje); return; }

        if (d.quitar) {
            btn.closest(d.quitar)?.remove();
            Q.aviso(r.mensaje);
        } else if (d.recargar !== "false") {
            sessionStorage.setItem("q-aviso", r.mensaje);
            location.reload();
        } else {
            Q.aviso(r.mensaje);
        }
    } finally {
        btn.disabled = false;
    }
});

// Aviso guardado antes de recargar la página
(() => {
    try {
        const pendiente = sessionStorage.getItem("q-aviso");
        if (pendiente) {
            sessionStorage.removeItem("q-aviso");
            Q.aviso(pendiente);
        }
    } catch { /* sin sessionStorage: no pasa nada */ }
})();

// --------------------------------------------------------------------------
// Favoritos: el corazón alterna sin recargar.
document.addEventListener("click", async (ev) => {
    const btn = ev.target.closest("[data-favorito]");
    if (!btn) return;
    ev.preventDefault();
    ev.stopPropagation();

    if (btn.dataset.login) {
        location.href = btn.dataset.login;
        return;
    }

    btn.disabled = true;
    const r = await Q.post(`/Favoritos/Alternar/${btn.dataset.favorito}`);
    btn.disabled = false;
    if (!r.ok) { Q.error(r.mensaje); return; }

    const activo = r.extra && r.extra.favorito;
    const icono = btn.querySelector("i");
    icono.className = activo ? "bi bi-heart-fill" : "bi bi-heart";
    btn.setAttribute("aria-pressed", activo ? "true" : "false");
    btn.setAttribute("aria-label", activo ? "Quitar de favoritas" : "Guardar en favoritas");
    Q.aviso(r.mensaje);

    if (!activo && btn.dataset.quitarAlDesmarcar) btn.closest(".mascota")?.remove();
});

// --------------------------------------------------------------------------
// Modales con formularios parciales (catálogos). El botón indica qué vista
// cargar: <button data-modal="/Catalogos/FormRaza/4">
const modalEl = document.getElementById("modalGeneral");

function prepararFormularioModal(contenedor) {
    const form = contenedor.querySelector("form[data-ajax]");
    if (!form) return;
    if (window.jQuery && $.validator && $.validator.unobtrusive) {
        $(form).removeData("validator").removeData("unobtrusiveValidation");
        $.validator.unobtrusive.parse(form);
    }

    form.addEventListener("submit", async (ev) => {
        ev.preventDefault();
        if (window.jQuery && $(form).valid && !$(form).valid()) return;

        const enviar = form.querySelector('[type="submit"]');
        if (enviar) enviar.disabled = true;
        const r = await Q.post(form.action, new FormData(form));
        if (enviar) enviar.disabled = false;

        if (r.html) {
            contenedor.innerHTML = r.html;
            prepararFormularioModal(contenedor);
            return;
        }
        if (!r.ok) { Q.error(r.mensaje); return; }

        bootstrap.Modal.getInstance(modalEl)?.hide();
        sessionStorage.setItem("q-aviso", r.mensaje);
        location.reload();
    });

    const primero = form.querySelector("input:not([type=hidden]), select, textarea");
    modalEl.addEventListener("shown.bs.modal", () => primero?.focus(), { once: true });
}

document.addEventListener("click", async (ev) => {
    const btn = ev.target.closest("[data-modal]");
    if (!btn || !modalEl) return;
    ev.preventDefault();

    const contenido = modalEl.querySelector(".modal-content");
    const r = await fetch(btn.dataset.modal, { headers: { "X-Requested-With": "XMLHttpRequest" } });
    if (!r.ok) { Q.error("No se pudo abrir el formulario."); return; }

    contenido.innerHTML = await r.text();
    prepararFormularioModal(contenido);
    bootstrap.Modal.getOrCreateInstance(modalEl).show();
});

// --------------------------------------------------------------------------
// Vista previa de imágenes elegidas en un <input type="file" data-vista-previa="#id">
document.addEventListener("change", (ev) => {
    const input = ev.target.closest("input[type=file][data-vista-previa]");
    if (!input) return;
    const destino = document.querySelector(input.dataset.vistaPrevia);
    if (!destino) return;

    destino.innerHTML = "";
    [...input.files].forEach((archivo) => {
        if (!archivo.type.startsWith("image/")) return;
        const img = document.createElement("img");
        img.src = URL.createObjectURL(archivo);
        img.alt = archivo.name;
        img.onload = () => URL.revokeObjectURL(img.src);
        destino.appendChild(img);
    });
});

// --------------------------------------------------------------------------
// Provincia → localidad: <select data-localidades="#LocalidadId"> recarga el
// combo de localidades cuando cambia la provincia.
document.addEventListener("change", async (ev) => {
    const provincia = ev.target.closest("select[data-localidades]");
    if (!provincia) return;
    const destino = document.querySelector(provincia.dataset.localidades);
    if (!destino) return;

    const vacio = destino.dataset.vacio || "Elegí…";
    destino.innerHTML = `<option value="">${provincia.value ? "Cargando…" : vacio}</option>`;
    if (!provincia.value) return;

    const r = await fetch(`/Ubicacion/Localidades?provinciaId=${encodeURIComponent(provincia.value)}`);
    const lista = await r.json();
    destino.innerHTML = `<option value="">${vacio}</option>`;
    lista.forEach((l) => destino.add(new Option(l.nombre, l.id)));
});

// Formularios que se envían solos al cambiar un combo (filtros por provincia).
document.addEventListener("change", (ev) => {
    const form = ev.target.closest("form[data-autoenviar]");
    if (form && ev.target.matches("select")) form.submit();
});

// Copiar alias o CBU al portapapeles.
document.addEventListener("click", async (ev) => {
    const btn = ev.target.closest("[data-copiar]");
    if (!btn) return;
    try {
        await navigator.clipboard.writeText(btn.dataset.copiar);
        Q.aviso("Copiado. Pegalo en la app de tu banco.");
    } catch {
        Q.error("No se pudo copiar. Seleccioná el texto y copialo a mano.");
    }
});

// Formulario de publicación: muestra los campos que corresponden al tipo elegido.
(() => {
    const radios = document.querySelectorAll('input[type=radio][name="Tipo"]');
    const oculto = document.querySelector('input[type=hidden][name="Tipo"]');
    if (!radios.length && !oculto) return;

    const tipoActual = () => (document.querySelector('input[type=radio][name="Tipo"]:checked') || oculto)?.value;
    const aplicar = () => {
        const tipo = tipoActual();
        document.querySelectorAll("[data-solo-tipo]").forEach((el) => { el.hidden = el.dataset.soloTipo !== tipo; });
        document.querySelectorAll("[data-ocultar-tipo]").forEach((el) => { el.hidden = el.dataset.ocultarTipo === tipo; });
    };
    radios.forEach((r) => r.addEventListener("change", aplicar));
    aplicar();
})();

// --------------------------------------------------------------------------
// Acciones que piden un motivo (rechazar, retirar): abren SweetAlert con un
// cuadro de texto y mandan { motivo } por POST. Ej.:
// <button data-motivo="/Admin/Rechazar/3" data-titulo="Rechazar a Lola"
//         data-etiqueta="Motivo" data-ejemplo="Ej.: …" data-quitar=".moderacion">
document.addEventListener("click", async (ev) => {
    const btn = ev.target.closest("[data-motivo]");
    if (!btn) return;
    ev.preventDefault();
    const d = btn.dataset;

    const { value: motivo, isConfirmed } = await Swal.fire({
        title: d.titulo || "Indicá el motivo",
        input: "textarea",
        inputLabel: d.etiqueta || "Motivo",
        inputPlaceholder: d.ejemplo || "",
        inputAttributes: { maxlength: "500" },
        showCancelButton: true,
        confirmButtonText: d.boton || "Rechazar",
        cancelButtonText: "Volver",
        confirmButtonColor: Q.colores.peligro,
        reverseButtons: true,
        inputValidator: (v) => (!v || v.trim().length < 10) ? "Escribí al menos 10 caracteres." : undefined
    });
    if (!isConfirmed) return;

    btn.disabled = true;
    const r = await Q.post(d.motivo, { motivo });
    btn.disabled = false;
    if (!r.ok) { Q.error(r.mensaje); return; }
    if (d.quitar) { btn.closest(d.quitar)?.remove(); Q.aviso(r.mensaje); }
    else { sessionStorage.setItem("q-aviso", r.mensaje); location.reload(); }
});
