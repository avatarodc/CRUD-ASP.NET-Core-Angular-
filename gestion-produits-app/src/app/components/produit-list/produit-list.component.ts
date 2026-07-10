import { Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Produit } from '../../models/produit.model';
import { ProduitService } from '../../services/produit.service';

@Component({
    selector: 'app-produit-list',
    templateUrl: './produit-list.component.html',
    styleUrls: ['./produit-list.component.css'],
    standalone: false
})
export class ProduitListComponent implements OnInit {
  produits: Produit[] = [];
  loading = true;
  errorMessage = '';
  successMessage = '';

  // Modal formulaire
  showFormModal = false;
  isEditMode = false;
  editingId?: number;
  form!: FormGroup;
  isSubmitting = false;
  formError = '';

  // Modal suppression
  showDeleteModal = false;
  deletingId?: number;
  deletingName = '';

  constructor(
    private produitService: ProduitService,
    private fb: FormBuilder
  ) {}

  ngOnInit(): void {
    this.initForm();
    this.loadProduits();
  }

  private initForm(): void {
    this.form = this.fb.group({
      nom:         ['', [Validators.required, Validators.maxLength(100)]],
      description: [''],
      prix:        [null, [Validators.required, Validators.min(0.01)]],
      quantite:    [null, [Validators.required, Validators.min(0)]]
    });
  }

  loadProduits(): void {
    this.loading = true;
    this.produitService.getProduits().subscribe({
      next: (produits) => {
        this.produits = produits;
        this.errorMessage = '';
        this.loading = false;
      },
      error: (err: any) => {
        this.errorMessage = err.message;
        this.loading = false;
      }
    });
  }

  // ── Modal formulaire ─────────────────────────────────────────
  openCreateModal(): void {
    this.isEditMode = false;
    this.editingId = undefined;
    this.formError = '';
    this.form.reset({ nom: '', description: '', prix: null, quantite: null });
    this.showFormModal = true;
  }

  openEditModal(produit: Produit): void {
    this.isEditMode = true;
    this.editingId = produit.id;
    this.formError = '';
    this.form.patchValue(produit);
    this.showFormModal = true;
  }

  closeFormModal(): void {
    this.showFormModal = false;
    this.form.reset();
    this.formError = '';
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.isSubmitting = true;
    this.formError = '';
    const dto = this.form.value;

    const op = this.isEditMode
      ? this.produitService.updateProduit(this.editingId!, dto)
      : this.produitService.createProduit(dto);

    op.subscribe({
      next: () => {
        this.closeFormModal();
        this.successMessage = this.isEditMode ? 'Produit modifié avec succès' : 'Produit créé avec succès';
        this.isSubmitting = false;
        this.loading = true;
        this.loadProduits();
        setTimeout(() => this.successMessage = '', 3000);
      },
      error: (err: any) => {
        this.formError = err.message;
        this.isSubmitting = false;
      }
    });
  }

  // ── Modal suppression ────────────────────────────────────────
  openDeleteModal(produit: Produit): void {
    this.deletingId = produit.id;
    this.deletingName = produit.nom;
    this.showDeleteModal = true;
  }

  closeDeleteModal(): void {
    this.deletingId = undefined;
    this.deletingName = '';
    this.showDeleteModal = false;
  }

  confirmDelete(): void {
    if (!this.deletingId) return;
    this.produitService.deleteProduit(this.deletingId).subscribe({
      next: () => {
        this.closeDeleteModal();
        this.successMessage = 'Produit supprimé avec succès';
        this.loading = true;
        this.loadProduits();
        setTimeout(() => this.successMessage = '', 3000);
      },
      error: (err: any) => {
        this.errorMessage = err.message;
        this.closeDeleteModal();
      }
    });
  }
}
