// ── Upload zone drag-drop ──────────────────────────────────────────────────
document.addEventListener('DOMContentLoaded', () => {
    const zone = document.getElementById('uploadZone');
    const input = document.getElementById('fileInput');
    const fileList = document.getElementById('fileList');
    let selectedFiles = new DataTransfer();

    if (!zone) return;

    zone.addEventListener('click', () => input.click());

    zone.addEventListener('dragover', e => {
        e.preventDefault();
        zone.classList.add('dragover');
    });
    zone.addEventListener('dragleave', () => zone.classList.remove('dragover'));
    zone.addEventListener('drop', e => {
        e.preventDefault();
        zone.classList.remove('dragover');
        addFiles(e.dataTransfer.files);
    });

    input.addEventListener('change', () => addFiles(input.files));

    function addFiles(files) {
        for (const f of files) {
            const alreadyAdded = [...selectedFiles.files].some(x => x.name === f.name);
            if (!alreadyAdded) selectedFiles.items.add(f);
        }
        input.files = selectedFiles.files;
        renderList();
    }

    function removeFile(name) {
        const dt = new DataTransfer();
        for (const f of selectedFiles.files) {
            if (f.name !== name) dt.items.add(f);
        }
        selectedFiles = dt;
        input.files = selectedFiles.files;
        renderList();
    }

    function renderList() {
        if (!fileList) return;
        fileList.innerHTML = '';
        for (const f of selectedFiles.files) {
            const li = document.createElement('li');
            li.className = 'file-item';
            li.innerHTML = `<span class="file-name">📄 ${f.name}</span>
                <span class="file-remove" title="Remover" onclick="removeFileByName('${f.name}')">✕</span>`;
            fileList.appendChild(li);
        }
        const count = document.getElementById('fileCount');
        if (count) count.textContent = selectedFiles.files.length > 0
            ? `${selectedFiles.files.length} arquivo(s) selecionado(s)` : '';
    }

    window.removeFileByName = removeFile;
});
