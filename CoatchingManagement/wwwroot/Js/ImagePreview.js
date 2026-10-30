window.previewStudentImage = function (inputElement, previewImgId) {
    const file = inputElement.files[0];
    const previewImg = document.getElementById(previewImgId);

    if (!file) {
        if (previewImg) previewImg.style.display = 'none';
        return;
    }

    // 1. File size check (500 KB Limit = 500 * 1024 bytes)
    const maxSizeInBytes = 500 * 1024;
    if (file.size > maxSizeInBytes) {
        alert("File size exceeds 500 KB! Please select a smaller image.");
        inputElement.value = ""; // Input selection clear karein
        if (previewImg) {
            previewImg.src = "";
            previewImg.style.display = 'none';
        }
        return;
    }

    // 2. FileReader se Image preview render karna
    const reader = new FileReader();
    reader.onload = function (e) {
        if (previewImg) {
            previewImg.src = e.target.result;
            previewImg.style.display = 'block';
        }
    };
    reader.readAsDataURL(file);
};